using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Tack.Core.Threading;
using Windows.UI.ViewManagement;
using FeltSetting = Tack.Core.Appearance.Felt;
using PaperSetting = Tack.Core.Appearance.NotePaper;

namespace Tack.Board.Theme;

/// <summary>
/// The board's colours for the Windows app theme (light or dark), for high
/// contrast, and for the felt and note paper the user picked, as the XAML
/// board's theme has them, read from Windows' own UI settings instead of a
/// XAML root. <see cref="Changed"/> fires on the UI thread whenever any of
/// them changes. The frame is the chrome's own business.
/// </summary>
sealed class BoardTheme
{
    readonly UISettings _settings = new();
    readonly AccessibilitySettings _accessibility = new();
    readonly ThemeChoice _choice;
    FeltSetting _felt = FeltSetting.Default;
    PaperSetting _paper = PaperSetting.Default;

    public BoardTheme(IUiQueue ui, ThemeChoice choice)
    {
        _choice = choice;
        // Raised on another thread, for the app theme, the accent and high contrast alike.
        _settings.ColorValuesChanged += (_, _) => ui.Post(() => Refresh());
        _settings.AnimationsEnabledChanged += (_, _) => ui.Post(() => AnimationsChanged?.Invoke());
        Read();
    }

    public event Action? Changed;

    /// <summary>Windows' "Animation effects" were turned on or off; on the UI thread, as the XAML board followed them.</summary>
    public event Action? AnimationsChanged;

    public bool IsDark { get; private set; }

    public bool IsHighContrast { get; private set; }

    /// <summary>Windows' "Animation effects": off asks for less motion.</summary>
    public bool AnimationsEnabled => _settings.AnimationsEnabled;

    /// <summary>The user's felt, and the light and shade over it, in this theme.</summary>
    public FeltTones FeltTones { get; private set; } = FeltTones.For(FeltSetting.Default, default, dark: false);

    /// <summary>The note paper and the link colours on it, in this theme.</summary>
    public PaperTones Note { get; private set; } = PaperTones.For(PaperSetting.Default, dark: false);

    /// <summary>The tip slip's paper and ink, from the note paper, in this theme.</summary>
    public HintTones Hint { get; private set; } = HintTones.For(PaperSetting.Default, dark: false);

    /// <summary>Photo paper.</summary>
    public Rgb Paper => IsDark ? new Rgb(0xeb, 0xe8, 0xe2) : new Rgb(0xfb, 0xfa, 0xf7);

    /// <summary>A photo with no picture yet.</summary>
    public Rgb PhotoEmpty => IsDark ? new Rgb(0xb9, 0xb4, 0xab) : new Rgb(0xdc, 0xd8, 0xd0);

    /// <summary>The board facing away from the light while folded up: the felt's own shadow.</summary>
    public Rgba Unlit => FeltTones.Unlit;

    /// <summary>The system colours high contrast draws with.</summary>
    public Rgba Canvas { get; private set; }

    public Rgba CanvasText { get; private set; }

    public Rgba LinkText { get; private set; }

    public Rgba Highlight { get; private set; }

    public Rgba HighlightText { get; private set; }

    public Rgba ButtonFace { get; private set; }

    public Rgba ButtonText { get; private set; }

    /// <summary>The small print under a hovered print, embossed on the felt.</summary>
    public Rgba CaptionInk => IsDark ? new Rgba(226, 240, 231, 0.80) : new Rgba(236, 246, 239, 0.86);

    /// <summary>
    /// Takes the user's felt and note paper; raises <see cref="Changed"/> if
    /// that changes any colour, and says whether it did.
    /// </summary>
    public bool Follow(FeltSetting felt, PaperSetting paper)
    {
        if (felt == _felt && paper == _paper)
        {
            return false;
        }
        (_felt, _paper) = (felt, paper);
        return Refresh();
    }

    bool Refresh()
    {
        var before = Snapshot();
        Read();
        if (before == Snapshot())
        {
            return false;
        }
        Changed?.Invoke();
        return true;
    }

    (bool, bool, Rgba, Rgba, Rgba, (Rgba, Rgba, Rgba, Rgba), FeltTones, PaperTones, HintTones) Snapshot() =>
        (IsDark, IsHighContrast, Canvas, CanvasText, LinkText, (Highlight, HighlightText, ButtonFace, ButtonText), FeltTones, Note, Hint);

    void Read()
    {
        // Windows' own test for the app theme: a dark theme has a black background.
        var background = _settings.GetColorValue(UIColorType.Background);
        IsDark = _choice switch
        {
            ThemeChoice.Light => false,
            ThemeChoice.Dark => true,
            _ => background.R == 0 && background.G == 0 && background.B == 0,
        };
        IsHighContrast = _accessibility.HighContrast;
        Canvas = _settings.UIElementColor(UIElementType.Window).ToRgba();
        CanvasText = _settings.UIElementColor(UIElementType.WindowText).ToRgba();
        LinkText = _settings.UIElementColor(UIElementType.Hotlight).ToRgba();
        Highlight = _settings.UIElementColor(UIElementType.Highlight).ToRgba();
        HighlightText = _settings.UIElementColor(UIElementType.HighlightText).ToRgba();
        ButtonFace = _settings.UIElementColor(UIElementType.ButtonFace).ToRgba();
        ButtonText = _settings.UIElementColor(UIElementType.ButtonText).ToRgba();
        var accent = _settings.GetColorValue(UIColorType.Accent).ToRgb();
        FeltTones = FeltTones.For(_felt, accent, IsDark);
        Note = PaperTones.For(_paper, IsDark);
        Hint = HintTones.For(_paper, IsDark);
    }

    /// <summary>A pin's baked art for this theme: "pin-sage" is "pin-sage-light" or "pin-sage-dark".</summary>
    public string Themed(string name) => $"{name}-{(IsDark ? "dark" : "light")}";

    /// <summary>A pin head's name in the art.</summary>
    public static string PinName(PinColor color) => $"pin-{color.ToString().ToLowerInvariant()}";
}
