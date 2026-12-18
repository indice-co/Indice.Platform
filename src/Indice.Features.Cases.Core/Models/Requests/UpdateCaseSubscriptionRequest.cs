namespace Indice.Features.Cases.Core.Models.Requests;

/// <summary>The request to subscribe to the new comments of a case, or to mute the subscription.</summary>
public class UpdateCaseSubscriptionRequest
{
    /// <summary><see langword="false"/> subscribes the user, or unmutes their subscription. <see langword="true"/> mutes it. Required.</summary>
    public bool? IsMuted { get; set; }
}
