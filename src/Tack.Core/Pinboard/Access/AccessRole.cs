namespace Tack.Core.Pinboard.Access;

/// <summary>What kind of control an element of the board's screen-reader tree is, as screen readers name it.</summary>
public enum AccessRole
{
    List,

    ListItem,

    Button,

    Text,

    Group,
}
