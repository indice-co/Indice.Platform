using Indice.Events;
using Indice.Features.Cases.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Indice.Features.Cases.Core.Events.Handlers;

/// <summary>Finds who subscribed to the case of a new comment and publishes the <see cref="CaseCommentNotificationEvent"/> with them.</summary>
internal class CaseCommentNotificationHandler : IPlatformEventHandler<CaseCommentAddedEvent>
{
    private readonly CasesDbContext _dbContext;
    private readonly IPlatformEventService _platformEventService;

    public CaseCommentNotificationHandler(CasesDbContext dbContext, IPlatformEventService platformEventService) {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _platformEventService = platformEventService ?? throw new ArgumentNullException(nameof(platformEventService));
    }

    public async Task Handle(CaseCommentAddedEvent @event, PlatformEventArgs args) {
        var authorId = @event.CreatedBy.Id;
        var @case = await _dbContext.Cases
            .AsNoTracking()
            .Where(x => x.Id == @event.CaseId)
            .Select(x => new {
                x.ReferenceNumber,
                Subscribers = x.Subscriptions
                    // A private comment never reaches a customer.
                    .Where(s => !s.IsMuted && s.UserId != authorId && (!s.IsCustomer || !@event.Private))
                    .Select(s => new CaseSubscriber {
                        UserId = s.UserId,
                        Name = s.Name,
                        Email = s.Email,
                        IsCustomer = s.IsCustomer
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync();
        if (@case is null || @case.Subscribers.Count == 0) {
            return;
        }
        await _platformEventService.Publish(new CaseCommentNotificationEvent {
            Comment = @event,
            ReferenceNumber = @case.ReferenceNumber,
            Subscribers = @case.Subscribers
        });
    }
}
