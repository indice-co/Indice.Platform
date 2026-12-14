namespace Indice.Features.Cases.Core.Services;

/// <summary>Cases resources describer. Extend this class for customization.</summary>
public class CasesMessageDescriber
{
    /// <summary>The comment to show at timeline when an agent edits a case.</summary>
    /// <param name="userName">The username of the actor.</param>
    /// <param name="email">The email of the actor.</param>
    /// <returns></returns>
    public virtual string EditCaseComment(string? userName, string? email)
        => string.Format(CasesResources.Culture, CasesResources.EditCaseComment, userName, email);

    /// <summary>The comment to show at timeline when an agent tries to bypass four-eyes principle.</summary>
    public virtual string BlockPreviousApproverComment
        => string.Format(CasesResources.Culture, CasesResources.BlockPreviousApproverComment);
    
    /// <summary>Block Previous approver comment with culture</summary>
    public string BlockPreviousApproverCommentWithCulture(string culture)
    {
        var cultureInfo = new System.Globalization.CultureInfo(culture);
        return string.Format(cultureInfo, CasesResources.BlockPreviousApproverComment);
    }

    /// <summary>The subject of the email that notifies the back-office about a comment of a customer.</summary>
    /// <param name="caseReference">The reference number of the case, or its id when it has none.</param>
    public virtual string CommentAddedEmailSubject(string caseReference)
        => string.Format(CasesResources.Culture, CasesResources.CommentAddedEmailSubject, caseReference);

    /// <summary>The HTML body of the email that notifies the back-office about a comment of a customer.</summary>
    /// <param name="caseReference">The reference number of the case, or its id when it has none.</param>
    /// <param name="userName">The name of the customer that wrote the comment, HTML encoded.</param>
    /// <param name="comment">The text of the comment, HTML encoded.</param>
    public virtual string CommentAddedEmailBody(string caseReference, string? userName, string? comment)
        => string.Format(CasesResources.Culture, CasesResources.CommentAddedEmailBody, caseReference, userName, comment);
}
