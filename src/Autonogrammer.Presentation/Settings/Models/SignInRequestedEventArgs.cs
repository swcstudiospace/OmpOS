namespace Autonogrammer.Presentation.Settings.Models;

/// <summary>An engine sign-in the Models page asked the host to start in a terminal.</summary>
public sealed class SignInRequestedEventArgs : EventArgs
{
    /// <summary>Creates the arguments.</summary>
    /// <param name="providerId">The catalogue id of the provider to sign in.</param>
    /// <param name="displayName">The name shown on the card.</param>
    /// <param name="loginCommand">The engine command that performs the sign-in, such as <c>omp login muse-code</c>.</param>
    /// <param name="card">The card that asked for the sign-in, or null.</param>
    public SignInRequestedEventArgs(string providerId, string displayName, string loginCommand, ProviderListingCardModel? card = null)
    {
        ProviderId = providerId;
        DisplayName = displayName;
        LoginCommand = loginCommand;
        Card = card;
    }

    /// <summary>Gets the catalogue id of the provider to sign in.</summary>
    public string ProviderId { get; }

    /// <summary>Gets the name shown on the card.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the engine command that performs the sign-in.</summary>
    public string LoginCommand { get; }

    /// <summary>Gets the card that asked for the sign-in, or null.</summary>
    public ProviderListingCardModel? Card { get; }

}
