using System.Net;
using Indice.Events;
using Indice.Features.Cases.Core.Data;
using Indice.Features.Cases.Core.Services;
using Indice.Services;
using Microsoft.EntityFrameworkCore;

namespace Indice.Features.Cases.Core.Events.Handlers;

/// <summary>
/// Sends an email to the back-office when a customer comments on a case. It goes to the user the case is assigned to, or,
/// when the case is not assigned, to the user that created it unless that user wrote the comment.
/// <para>
/// Not registered by default. Add it with <c>AddCaseEventHandler&lt;CaseCommentAddedEvent, CaseCommentAddedEmailHandler&gt;()</c>.
/// It does nothing when no <see cref="IEmailService"/> is registered.
/// </para>
/// </summary>
public class CaseCommentAddedEmailHandler : IPlatformEventHandler<CaseCommentAddedEvent>
{
    private readonly CasesDbContext _dbContext;
    private readonly CasesMessageDescriber _messageDescriber;
    private readonly IEmailService? _emailService;

    /// <summary>Creates a new instance of <see cref="CaseCommentAddedEmailHandler"/>.</summary>
    /// <param name="dbContext">The cases database context.</param>
    /// <param name="messageDescriber">Provides the subject and the body of the email.</param>
    /// <param name="emailService">The email service, when the host has registered one.</param>
    public CaseCommentAddedEmailHandler(CasesDbContext dbContext, CasesMessageDescriber messageDescriber, IEmailService? emailService = null) {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _messageDescriber = messageDescriber ?? throw new ArgumentNullException(nameof(messageDescriber));
        _emailService = emailService;
    }

    /// <inheritdoc/>
    public async Task Handle(CaseCommentAddedEvent @event, PlatformEventArgs args) {
        // Only what a customer wrote. The comment of an upload is not one.
        if (_emailService is null || !@event.IsCustomer || @event.AttachmentId is not null) {
            return;
        }
        var @case = await _dbContext.Cases
            .AsNoTracking()
            .Where(x => x.Id == @event.CaseId)
            .Select(x => new {
                x.ReferenceNumber,
                AssignedToEmail = x.AssignedTo!.Email,
                CreatedById = x.CreatedBy.Id,
                CreatedByEmail = x.CreatedBy.Email
            })
            .SingleOrDefaultAsync();
        if (@case is null) {
            return;
        }
        var recipient = @case.AssignedToEmail;
        if (string.IsNullOrWhiteSpace(recipient) && @case.CreatedById != @event.CreatedBy.Id) {
            recipient = @case.CreatedByEmail;
        }
        if (string.IsNullOrWhiteSpace(recipient)) {
            return;
        }
        var caseReference = @case.ReferenceNumber ?? @event.CaseId.ToString();
        await _emailService.SendAsync(
            recipient,
            _messageDescriber.CommentAddedEmailSubject(caseReference),
            _messageDescriber.CommentAddedEmailBody(
                caseReference,
                WebUtility.HtmlEncode(@event.CreatedBy.Name),
                WebUtility.HtmlEncode(@event.Text)?.ReplaceLineEndings("<br />")));
    }
}
