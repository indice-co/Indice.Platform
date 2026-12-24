using System.Text;
using Indice.Events;
using Indice.Features.Cases.Core;
using Indice.Features.Cases.Core.Data;
using Indice.Features.Cases.Core.Data.Models;
using Indice.Features.Cases.Core.Events;
using Indice.Features.Cases.Core.Models;
using Indice.Features.Cases.Core.Services;
using Indice.Features.Cases.Core.Services.Abstractions;
using Indice.Features.Cases.Core.Services.CaseMessageService;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Indice.Features.Cases.Tests;

public class CaseCommentAddedEventTests
{
    private static readonly UserActor Customer = new() { Id = "customer", Name = "Customer", Email = "customer@example.test" };
    private static readonly UserActor Agent = new() { Id = "agent", Name = "Agent", Email = "agent@example.test" };

    private static ServiceProvider BuildServices() {
        var database = Guid.NewGuid().ToString();
        var services = new ServiceCollection()
            .AddDbContext<CasesDbContext>(builder => builder.UseInMemoryDatabase(database))
            .Configure<CasesOptions>(options => { });
        services.AddLogging();
        services.AddSingleton(Substitute.For<IPlatformEventService>());
        services.AddSingleton(Substitute.For<ISchemaValidator>());
        services.AddTransient<ICaseAttachmentScanService, CaseAttachmentScanService>();
        services.AddTransient<IAdminCaseMessageService, AdminCaseMessageService>();
        services.AddTransient<IMyCaseMessageService, MyCaseMessageService>();
        return services.BuildServiceProvider();
    }

    private static AuditMeta Audit(UserActor user) => new() { Id = user.Id, Name = user.Name, Email = user.Email, When = DateTimeOffset.UtcNow };

    /// <summary>Adds a submitted case that the customer owns.</summary>
    private static async Task<Guid> SeedCase(CasesDbContext db, UserActor createdBy) {
        var type = new DbCaseType { Id = Guid.NewGuid(), Code = $"T{Guid.NewGuid():N}", Title = "Type", DataSchema = "{}" };
        var @case = new DbCase {
            Id = Guid.NewGuid(), CaseTypeId = type.Id, Channel = "External", ReferenceNumber = "REF-1", CreatedBy = Audit(createdBy),
            Owner = new ContactMeta { UserId = Customer.Id }
        };
        db.CaseTypes.Add(type);
        db.Cases.Add(@case);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return @case.Id;
    }

    [Fact]
    public async Task Comment_of_a_customer_publishes_the_event() {
        await using var services = BuildServices();
        var caseId = await SeedCase(services.GetRequiredService<CasesDbContext>(), Customer);

        await services.GetRequiredService<IMyCaseMessageService>().Send(caseId, Customer, new Message { Comment = "Any news?" });

        var comment = await services.GetRequiredService<CasesDbContext>().Comments.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
        await services.GetRequiredService<IPlatformEventService>().Received(1).Publish(Arg.Is<IPlatformEvent>(e => e is CaseCommentAddedEvent &&
            ((CaseCommentAddedEvent)e).CaseId == caseId &&
            ((CaseCommentAddedEvent)e).CommentId == comment.Id &&
            ((CaseCommentAddedEvent)e).Text == "Any news?" &&
            ((CaseCommentAddedEvent)e).IsCustomer &&
            !((CaseCommentAddedEvent)e).Private &&
            ((CaseCommentAddedEvent)e).AttachmentId == null &&
            ((CaseCommentAddedEvent)e).CreatedBy.Id == Customer.Id));
    }

    [Fact]
    public async Task Comment_of_the_back_office_publishes_the_event() {
        await using var services = BuildServices();
        var db = services.GetRequiredService<CasesDbContext>();
        var caseId = await SeedCase(db, Customer);
        var first = new DbComment { CaseId = caseId, Text = "First", IsCustomer = true, CreatedBy = Audit(Customer) };
        db.Comments.Add(first);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await services.GetRequiredService<IAdminCaseMessageService>().Send(caseId, Agent, new Message { Comment = "Internal note", ReplyToCommentId = first.Id });

        // Only the new comment, not the one that was already stored.
        var events = services.GetRequiredService<IPlatformEventService>();
        await events.Received(1).Publish(Arg.Is<IPlatformEvent>(e => e is CaseCommentAddedEvent));
        await events.Received(1).Publish(Arg.Is<IPlatformEvent>(e => e is CaseCommentAddedEvent &&
            ((CaseCommentAddedEvent)e).Text == "Internal note" &&
            !((CaseCommentAddedEvent)e).IsCustomer &&
            ((CaseCommentAddedEvent)e).Private &&
            ((CaseCommentAddedEvent)e).ReplyToCommentId == first.Id &&
            ((CaseCommentAddedEvent)e).CreatedBy.Id == Agent.Id));
    }

    [Fact]
    public async Task Comment_of_an_upload_publishes_the_event_with_the_attachment() {
        await using var services = BuildServices();
        var caseId = await SeedCase(services.GetRequiredService<CasesDbContext>(), Customer);

        var attachmentId = await services.GetRequiredService<IMyCaseMessageService>().Send(caseId, Customer, new Message {
            FileName = "document.txt",
            FileStreamAccessor = () => new MemoryStream(Encoding.UTF8.GetBytes("case document"))
        });

        await services.GetRequiredService<IPlatformEventService>().Received(1).Publish(Arg.Is<IPlatformEvent>(e => e is CaseCommentAddedEvent &&
            ((CaseCommentAddedEvent)e).AttachmentId == attachmentId &&
            ((CaseCommentAddedEvent)e).IsCustomer));
    }

    [Fact]
    public async Task Message_without_a_comment_publishes_no_event() {
        await using var services = BuildServices();
        var db = services.GetRequiredService<CasesDbContext>();
        var caseId = await SeedCase(db, Customer);
        var caseTypeId = await db.Cases.Select(x => x.CaseTypeId).SingleAsync(TestContext.Current.CancellationToken);
        db.CheckpointTypes.Add(new DbCheckpointType { Id = Guid.NewGuid(), CaseTypeId = caseTypeId, Code = "InProgress", Status = CaseStatus.InProgress });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await services.GetRequiredService<IAdminCaseMessageService>().Send(caseId, Agent, new Message { CheckpointTypeName = "InProgress" });

        await services.GetRequiredService<IPlatformEventService>().DidNotReceive().Publish(Arg.Is<IPlatformEvent>(e => e is CaseCommentAddedEvent));
    }

    [Fact]
    public async Task Comment_is_stored_when_its_event_is_published() {
        await using var services = BuildServices();
        var caseId = await SeedCase(services.GetRequiredService<CasesDbContext>(), Customer);
        // A handler runs in its own scope, so it only finds what is already saved.
        bool? storedOnPublish = null;
        services.GetRequiredService<IPlatformEventService>()
            .When(x => x.Publish(Arg.Is<IPlatformEvent>(e => e is CaseCommentAddedEvent)))
            .Do(call => {
                using var scope = services.CreateScope();
                var commentId = call.Arg<CaseCommentAddedEvent>().CommentId;
                storedOnPublish = scope.ServiceProvider.GetRequiredService<CasesDbContext>().Comments.Any(x => x.Id == commentId);
            });

        await services.GetRequiredService<IMyCaseMessageService>().Send(caseId, Customer, new Message { Comment = "Any news?" });

        Assert.True(storedOnPublish);
    }
}
