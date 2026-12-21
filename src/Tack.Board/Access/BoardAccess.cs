using System.Runtime.InteropServices.Marshalling;
using Tack.Board.Feedback;
using Tack.Board.Input;
using Tack.Board.Keys;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Access;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Simple = Windows.Win32.UI.Accessibility.IRawElementProviderSimple;

namespace Tack.Board.Access;

/// <summary>
/// The board for Narrator and other screen readers, as the XAML board's
/// automation (<see cref="BoardTree"/>'s tree, served from the input window
/// through <c>WM_GETOBJECT</c>): made only when a client first asks, and let
/// go with the window. The selection follows the keyboard's focus, and
/// selecting or focusing a print moves the focus there; the buttons press as
/// clicks do. Screen readers are told when the row, a print's name, the
/// selection or the focus changes, and what the announcer says, and only
/// while one could be listening (<see cref="AccessEvents"/>). UI thread only.
/// </summary>
sealed unsafe class BoardAccess : IAccessServer
{
    readonly BoardContext _board;
    readonly AccessEvents _events = new();
    readonly Dictionary<string, AccessElement> _elements = [];
    readonly Dictionary<string, int> _ids = [];
    AccessRoot? _root;
    AccessTree? _tree;
    int _lastId;
    bool _empty = true;
    bool _rowPending;

    public BoardAccess(BoardContext board, BoardKeyboard keys, TipSlip tip, NoticePill notice, Announcer announcer)
    {
        _board = board;
        Scene = new AccessScene(board, keys, tip, notice, announcer);
        Actions = new AccessActions(board, keys, Scene);
        keys.Focus.SelectionMoved += SelectionMoved;
        keys.Focus.Moved += FocusMoved;
        keys.KeyboardChanged += on =>
        {
            if (on)
            {
                FocusMoved();
            }
        };
        announcer.Spoken += Said;
        tip.Moved += () => TopChanged(BoardTree.TipKey);
        notice.UndoChanged += () => TopChanged(BoardTree.UndoKey);
    }

    public AccessScene Scene { get; }

    /// <summary>The tree as the board is now, worked out again after every change.</summary>
    public AccessTree Tree => _tree ??= Scene.Build();

    /// <summary>The element's runtime id: unique within the board's window for as long as the element is in the tree.</summary>
    public int[] RuntimeId(string key)
    {
        if (!_ids.TryGetValue(key, out var id))
        {
            _ids[key] = id = ++_lastId;
        }
        return [(int)PInvoke.UiaAppendRuntimeId, id];
    }

    /// <summary>The element's IRawElementProviderFragment for UI Automation (AddRef'd); 0 if it is not in the tree.</summary>
    public nint Fragment(string? key) => Element(key) is { } element
        ? (nint)ComInterfaceMarshaller<IRawElementProviderFragment>.ConvertToUnmanaged(element) : 0;

    /// <summary>The element's IRawElementProviderSimple for UI Automation (AddRef'd); 0 if it is not in the tree.</summary>
    public nint Simple(string? key) => Element(key) is { } element
        ? (nint)ComInterfaceMarshaller<IRawElementProviderSimple>.ConvertToUnmanaged(element) : 0;

    public nint RootFragment() => _root is null ? 0 : (nint)ComInterfaceMarshaller<IRawElementProviderFragment>.ConvertToUnmanaged(_root);

    /// <summary>The list's selection: the selected print, if the list holds it.</summary>
    public nint Selection()
    {
        var selected = Simple(Scene.SelectedKey);
        try
        {
            return SafeArrays.Unknowns(selected == 0 ? [] : [selected]);
        }
        finally
        {
            if (selected != 0)
            {
                ComInterfaceMarshaller<IRawElementProviderSimple>.Free((void*)selected);
            }
        }
    }

    /// <summary>What a screen reader's select, focus and press do.</summary>
    public AccessActions Actions { get; }

    public nint? Answer(nint window, nuint wParam, nint lParam)
    {
        if ((int)lParam != PInvoke.UiaRootObjectId)
        {
            return null;
        }
        _root ??= new AccessRoot(this, window);
        _events.Served = true;
        _empty = Scene.Count == 0;
        var pointer = ComInterfaceMarshaller<IRawElementProviderSimple>.ConvertToUnmanaged(_root);
        try
        {
            return PInvoke.UiaReturnRawElementProvider((HWND)window, wParam, lParam, (Simple*)pointer).Value;
        }
        finally
        {
            ComInterfaceMarshaller<IRawElementProviderSimple>.Free(pointer);
        }
    }

    public void Closing(nint window)
    {
        if (_root is null)
        {
            return;
        }
        // UI Automation lets go of the window's tree and of every element it was handed.
        PInvoke.UiaReturnRawElementProvider((HWND)window, 0, 0, null);
        foreach (var element in _elements.Values)
        {
            Disconnect(element);
        }
        Disconnect(_root);
        (_root, _tree, _events.Served) = (null, null, false);
        _elements.Clear();
        _ids.Clear();
    }

    /// <summary>The prints the list holds changed (added, gone, reordered, kept, visuals made or let go): one event once the change settles.</summary>
    public void RowChanged()
    {
        _tree = null;
        if (!_events.Served || _rowPending)
        {
            return;
        }
        _rowPending = true;
        _board.Ui.Post(RaiseRowChanged);
    }

    /// <summary>A print changed: its name (kept, or its note's words) and its Keep button's name may have.</summary>
    public void Updated(PrintItem item, Print old)
    {
        _tree = null;
        if (!_events.Served || !_events.Listening)
        {
            return;
        }
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var (was, name) = (Labels.For(old, now), Labels.For(item.Print, now));
        if (was != name && Known(BoardTree.PrintKey(item.Id)) is { } print)
        {
            _events.Property(print, UIA_PROPERTY_ID.UIA_NamePropertyId, Variants.Text(was), Variants.Text(name));
        }
        if (old.Kept != item.Print.Kept && Known(BoardTree.KeepKey(item.Id)) is { } keep)
        {
            _events.Property(keep, UIA_PROPERTY_ID.UIA_NamePropertyId,
                Variants.Text(Labels.KeepButton(old.Kept)), Variants.Text(Labels.KeepButton(item.Print.Kept)));
        }
    }

    void RaiseRowChanged()
    {
        _rowPending = false;
        Prune();
        var empty = Scene.Count == 0;
        var was = _empty;
        _empty = empty;
        if (!_events.Listening || Element(BoardTree.BoardKey) is not { } list)
        {
            return;
        }
        _events.Structure(list, StructureChangeType.StructureChangeType_ChildrenInvalidated, RuntimeId(BoardTree.BoardKey));
        if (empty != was)
        {
            _events.Property(list, UIA_PROPERTY_ID.UIA_FullDescriptionPropertyId,
                Variants.Text(was ? Labels.EmptyBoard : ""), Variants.Text(empty ? Labels.EmptyBoard : ""));
        }
    }

    /// <summary>The selection follows the keyboard's focus, as the XAML board's peers said it.</summary>
    void SelectionMoved(PrintItem? old, PrintItem? now)
    {
        _tree = null;
        if (!_events.Served || !_events.Listening)
        {
            return;
        }
        if (old is not null && Known(BoardTree.PrintKey(old.Id)) is { } was)
        {
            _events.Property(was, UIA_PROPERTY_ID.UIA_SelectionItemIsSelectedPropertyId, Variants.Bool(true), Variants.Bool(false));
        }
        if (now is not null && Element(BoardTree.PrintKey(now.Id)) is { } selected)
        {
            _events.Property(selected, UIA_PROPERTY_ID.UIA_SelectionItemIsSelectedPropertyId, Variants.Bool(false), Variants.Bool(true));
            _events.Event(selected, UIA_EVENT_ID.UIA_SelectionItem_ElementSelectedEventId);
        }
    }

    /// <summary>The keyboard moved while the board's window has it: screen readers follow.</summary>
    void FocusMoved()
    {
        if (_events.Served && _events.Listening && Element(Scene.FocusKey) is { } focused)
        {
            _events.Event(focused, UIA_EVENT_ID.UIA_AutomationFocusChangedEventId);
        }
    }

    /// <summary>
    /// The announcer said something: a notification from the status line,
    /// which now holds the words. A screen reader hears it even if it never
    /// asked the board for its tree: the tree's root is made for it then.
    /// </summary>
    void Said(string text)
    {
        if (!_events.Listening || _board.Frame is not { } frame)
        {
            return;
        }
        _root ??= new AccessRoot(this, frame.Input.Handle);
        if (Element(BoardTree.StatusKey) is { } line)
        {
            _events.Notify(line, text, AccessProperties.Announcement);
        }
    }

    /// <summary>A top-level element came or went (the tip, the notice's Undo): screen readers hear the tree changed.</summary>
    void TopChanged(string key)
    {
        var was = Known(key);
        _tree = null;
        if (_root is null || !_events.Served || !_events.Listening)
        {
            return;
        }
        if (Element(key) is { } shown)
        {
            _events.Structure(shown, StructureChangeType.StructureChangeType_ChildAdded, RuntimeId(key));
        }
        else if (was is not null)
        {
            _events.Structure(_root, StructureChangeType.StructureChangeType_ChildRemoved, RuntimeId(key));
        }
    }

    /// <summary>The element for <paramref name="key"/>, made if need be; null if it is not in the tree.</summary>
    AccessElement? Element(string? key)
    {
        if (key is null || Tree.Find(key) is null)
        {
            return null;
        }
        if (!_elements.TryGetValue(key, out var element))
        {
            _elements[key] = element = new AccessElement(this, key);
        }
        return element;
    }

    /// <summary>The element for <paramref name="key"/> if a screen reader has already been handed it.</summary>
    AccessElement? Known(string key) => _elements.GetValueOrDefault(key);

    /// <summary>Elements no longer in the tree are forgotten; a screen reader still holding one hears it is gone.</summary>
    void Prune()
    {
        foreach (var key in _elements.Keys.Where(key => Tree.Find(key) is null).ToList())
        {
            _elements.Remove(key);
            _ids.Remove(key);
        }
    }

    static void Disconnect(IRawElementProviderSimple element)
    {
        var pointer = ComInterfaceMarshaller<IRawElementProviderSimple>.ConvertToUnmanaged(element);
        try
        {
            PInvoke.UiaDisconnectProvider((Simple*)pointer);
        }
        finally
        {
            ComInterfaceMarshaller<IRawElementProviderSimple>.Free(pointer);
        }
    }
}
