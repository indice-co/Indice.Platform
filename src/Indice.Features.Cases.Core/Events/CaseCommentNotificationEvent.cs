namespace Indice.Features.Cases.Core.Events;

/// <summary>
/// Published when a new comment has people to notify: the ones that subscribed to the case. Handle it to send them a message.
/// Needs <c>options.UseCommentNotifications&lt;THandler&gt;()</c>.
/// </summary>
public class CaseCommentNotificationEvent : ICaseEvent
{
    /// <summary>The comment that was added.</summary>
    public CaseCommentAddedEvent Comment { get; set; } = null!;
    /// <summary>The reference number of the case, if any.</summary>
    public string? ReferenceNumber { get; set; }
    /// <summary>
    /// The people to notify, never empty. Whoever wrote the comment is left out, and so are the customers when the comment is private.
    /// A user that subscribed both as a customer and as a back-officer is here twice.
    /// </summary>
    public List<CaseSubscriber> Subscribers { get; set; } = [];
}

/// <summary>A person to notify about a new comment.</summary>
public class CaseSubscriber
{
    /// <summary>The id of the user.</summary>
    public string UserId { get; set; } = null!;
    /// <summary>The name of the user, as it was when they last subscribed.</summary>
    public string? Name { get; set; }
    /// <summary>The email of the user, as it was when they last subscribed. It can be empty. Use the <see cref="UserId"/> to find the current one.</summary>
    public string? Email { get; set; }
    /// <summary>Whether the user subscribed as a customer or as a back-officer.</summary>
    public bool IsCustomer { get; set; }
}
