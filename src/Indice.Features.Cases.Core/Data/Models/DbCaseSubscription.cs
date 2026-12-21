namespace Indice.Features.Cases.Core.Data.Models;

/// <summary>A person that asked to be notified about the new comments of a case.</summary>
/// <remarks>The row stays when the person unsubscribes, with <see cref="IsMuted"/> set. It is deleted only with the case.</remarks>
public class DbCaseSubscription
{
    /// <summary>The id of the case.</summary>
    public Guid CaseId { get; set; }
    /// <summary>The id of the user.</summary>
    public string UserId { get; set; } = null!;
    /// <summary>Whether the user last subscribed as a customer, through the My cases API, or as a back-officer. A customer never hears about private comments.</summary>
    public bool IsCustomer { get; set; }
    /// <summary>The name of the user, as it was when they last subscribed.</summary>
    public string? Name { get; set; }
    /// <summary>The email of the user, as it was when they last subscribed. Empty when their token has none.</summary>
    public string? Email { get; set; }
    /// <summary>A muted subscription gets no notifications.</summary>
    public bool IsMuted { get; set; }
    /// <summary>When the user first subscribed.</summary>
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>When the user last subscribed, or when the subscription was muted.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
