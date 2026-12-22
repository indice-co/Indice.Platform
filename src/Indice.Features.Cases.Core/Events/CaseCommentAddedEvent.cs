using Indice.Features.Cases.Core.Models;

namespace Indice.Features.Cases.Core.Events;

/// <summary>
/// Published after a comment is stored on a case, whoever wrote it: a customer, the back-office or a workflow.
/// The comment that accompanies the upload of an attachment publishes it too.
/// </summary>
public class CaseCommentAddedEvent : ICaseEvent
{
    /// <summary>The case identifier.</summary>
    public Guid CaseId { get; set; }
    /// <summary>The comment identifier.</summary>
    public Guid CommentId { get; set; }
    /// <summary>The text of the comment.</summary>
    public string? Text { get; set; }
    /// <summary>Determines whether the comment was added through the My cases API.</summary>
    public bool IsCustomer { get; set; }
    /// <summary>Determines whether the comment is hidden from the customer.</summary>
    public bool Private { get; set; }
    /// <summary>The comment this one replies to, if any.</summary>
    public Guid? ReplyToCommentId { get; set; }
    /// <summary>The attachment the comment was stored with, if any.</summary>
    public Guid? AttachmentId { get; set; }
    /// <summary>The user that added the comment, and when.</summary>
    public AuditMeta CreatedBy { get; set; } = null!;
}
