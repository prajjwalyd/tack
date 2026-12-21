namespace Tack.Core.Phone;

/// <summary>NetBird on this PC, as the phone card and page describe it.</summary>
public enum NetBirdState
{
    /// <summary>Not installed.</summary>
    Missing,

    /// <summary>Installed, with its service stopped or not answering.</summary>
    NotRunning,

    /// <summary>Running, with no address on the NetBird network.</summary>
    Disconnected,

    /// <summary>Running, and waiting for the person to sign in: never signed in, the sign-in failed, or the session expired.</summary>
    SignIn,

    /// <summary>Connected by another Windows account on this PC, which alone may see its peers.</summary>
    OtherAccount,

    /// <summary>
    /// Connected, but NetBird reaches no other device from this PC: none is
    /// signed in to the account yet, or its access policies keep them apart.
    /// The board is served all the same, for the moment one appears.
    /// </summary>
    Alone,

    Connected,
}
