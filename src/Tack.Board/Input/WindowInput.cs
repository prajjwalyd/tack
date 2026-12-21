namespace Tack.Board.Input;

/// <summary>Everything the board's input window hands on: the pointer, the keyboard, and screen readers' requests.</summary>
readonly record struct WindowInput(IBoardPointer Pointer, IBoardKeys Keys, IAccessServer Access);
