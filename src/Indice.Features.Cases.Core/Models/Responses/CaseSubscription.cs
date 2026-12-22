namespace Indice.Features.Cases.Core.Models.Responses;

/// <summary>The subscription of the current user to the new comments of a case.</summary>
public class CaseSubscription
{
    /// <summary>Whether the user ever subscribed to the case. Stays <see langword="true"/> when the subscription is muted.</summary>
    public bool IsSubscribed { get; set; }
    /// <summary>Whether the subscription is muted. A muted subscription gets no notifications.</summary>
    public bool IsMuted { get; set; }
}
