# Messages domain · v8.64.1
Product doc: docs/Messaging-Product.md

## Glossary   <!-- draft -->
- **Campaign** (`DbCampaign`): one piece of content sent to an audience over one or more channels. Draft until `Published`.
- **Global campaign** (`IsGlobal`): targets the whole user base. It has no distribution list or recipient ids; inbox rows are created lazily per user.
- **Channel** (`MessageChannelKind`): Inbox, PushNotification, Email, SMS (flags). A campaign's channels are the keys of its `Content`.
- **Message** (`DbMessage`): one recipient's inbox copy of a campaign, with read/deleted state. The inbox API's `messageId` is the **campaign id**.
- **Message event** (`DbMessageEvent`): analytics log entry. `Type` is a `MessageEventType` name.
- **Contact** (`DbContact`): a recipient record. `RecipientId` is the correlation code (by default the user `sub`).
- **Anonymous contact** ?: a contact without `RecipientId`, matched by email/phone. Gets no Inbox or Push (`Contact.GetAvailableChannels`).
- **Contact resolution**: refreshing contact data and preferences from an external system through `IContactResolver` (`Resolved`, `LastResolutionDate`).
- **Distribution list** (`DbDistributionList`): a named set of contacts. **System-generated** lists are created for ad-hoc recipient campaigns (`NotificationsManager`).
- **Unsubscribed** (`DbDistributionListContact.Unsubscribed`): per-list opt-out flag. See the open questions.
- **Contact preference** (`DbContactPreference`): locale, commercial consent, and default channels per recipient. **Communication option** = the channels chosen for one message type.
- **Message type** (`DbMessageType`): a category with a `MessageTypeClassification` (System, Commercial, Info, Success, …). User channel preferences are keyed by it.
- **Template** (`DbTemplate`): reusable per-channel content. `TemplateType`: Full (usable for campaigns), Partial (Handlebars partial), Layout (wrapper).
- **Message sender** (`DbMessageSender`): a from-identity per channel. At most one is `IsDefault`.
- **Hit** (`DbHit`): a call-to-action click recorded by `_tracking/messages/cta/{trackingCode}`.
- **Campaign manager**: role `BasicRoleNames.CampaignManager`, which grants the management API.

## Status lifecycles   <!-- draft -->
- **Campaign**: Draft (`Published=false`) → Published. The transition happens in `CampaignService.Publish` (src/Indice.Features.Messages.Core/Services/CampaignService.cs), or the campaign is created already published (`CreateCampaignRequest.Published`; `NotificationsManager.SendMessageToRecipients` sets `Published = true`). There is no unpublish. Publishing again throws `CampaignAlreadyPublished`.
- **Inbox message**: unread → read (`MessageService.MarkAsRead`) ↔ unread (`MarkAsUnread`) → deleted (`MarkAsDeleted`) (src/Indice.Features.Messages.Core/Services/MessageService.cs). Repeating a transition throws a `BusinessException`. Bulk read/unread runs through `MarkReadEventHandler` and `MarkUnreadEventHandler`.
- **MessageEventType** values and who writes them:
  - `Created`: `ResolveMessageHandler.LogEvent`, one per channel.
  - `Sent`: `SendEmailHandler`, `SendSmsHandler` and `SendPushNotificationHandler`, with `Success` set to the provider result.
  - `Read`, `UnRead`, `Deleted`: `MessageService`.
  - `Opened` and `Delivered`: no writer found. They are only read in analytics, or not used at all.
- **Contact**: unresolved → resolved. `ResolveMessageHandler` re-resolves it when `LastResolutionDate` is older than `ContactRetainPeriodInDays` or the contact is empty.

## Business rules and invariants   <!-- review -->
- A published campaign cannot be updated (`CampaignService.Update`) or published again (`CampaignService.Publish`).
- On create, title is required unless a template is used, and it is at most 128 chars. Content keys must parse as `MessageChannelKind`. The template must exist and be of type Full. `ActivePeriod.To > From`. The action link must be absolute http(s) (src/Indice.Features.Messages.Core/Services/Validators/CampaignRequestValidator.cs).
- A global campaign must not have `RecipientListId` or `RecipientIds`. A non-global campaign needs `RecipientIds`, `RecipientListId` or `Recipients` (CreateCampaignRequestValidator.cs).
- At most 3 attachments per campaign created through `NotificationsManager` (src/Indice.Features.Messages.Core/Manager/NotificationsManager.cs).
- When no list is given, a system-generated distribution list is created, named `<title> - <timestamp>` (NotificationsManager.cs).
- Channel selection: start from the campaign's channels, AND them with the user's per-type channels (or default channels) unless `IgnoreUserPreferences`, drop Email without an email, drop SMS without a phone, and drop Inbox and Push for anonymous contacts (src/Indice.Features.Messages.Core/Models/Contact.cs `GetAvailableChannels`).
- Sends are scheduled at `ActivePeriod.From` (or now) (ResolveMessageHandler.cs). Inbox real-time notifications fire only while the campaign is active (`InboxMessageNotification.IsActive`), and their failures never fail the pipeline.
- An unpublished campaign's `ResolveMessageEvent` refreshes contacts but sends nothing (ResolveMessageHandler.cs).
- Template and message-type aliases are unique (`TemplateAliasExists`, `MessageTypeAliasExists`). A distribution list linked to campaigns cannot be deleted (`DistributionListAssociatedWithCampaigns`). A contact cannot be added twice to a list.
- Only one default sender: setting `IsDefault` clears the previous default (src/Indice.Features.Messages.Core/Services/MessageSenderService.cs). At startup a default Email sender is seeded from the first email provider (`StartupSeedHostedService`).
- Contact merge: the main contact needs a `RecipientId` and cannot be in its own duplicates list (src/Indice.Features.Messages.AspNetCore/Endpoints/ContactsHandlers.cs).
- Retention (when `DatabaseCleanUpOptions.Enabled`): published campaigns with Inbox are kept for 180 days, others for 120 days. Cleanup deletes the campaign, its events, attachments and system-generated list (src/Indice.Features.Messages.Core/Services/MessagingDatabaseCleanUpService.cs).

## Open questions
- [business] Should contacts flagged `Unsubscribed` on a list be excluded from campaign fan-out? No filter was found in `CampaignCreatedHandler` or `ContactService.GetList`.
- [business] Should a global push campaign broadcast while still a draft? `CampaignCreatedHandler` doesn't check `Published` for global push, and `CreateCampaignInternal` raises `CampaignCreatedEvent` for drafts too.
- [business] Is `ConsentCommercial` meant to gate Commercial-classified campaigns? It is stored and resolved, but no send-time check was found.
- [business] Can published campaigns be deleted? `CampaignService.Delete` has no guard.
- [business] Who should write `MessageEventType.Opened` and `Delivered`? Should provider webhooks (SendGrid/SmsUp) feed `Delivered`?
