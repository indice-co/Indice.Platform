# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [8.69.0]
### Changed
- Improved the performance of the Admin UI activity log list (`/api/activity-logs`) and each user's activity tab with index changes on `[auth].[ActivityLog]`. Without them, several list filters scanned the whole table (and its `ExtraData` JSON) for both the page and the total count:
  - `IX_ActivityLog_CreatedAt` now INCLUDEs `Succeeded` and `ResourceType`. This covers the newest-first page and the count when filtering by outcome or resource type.
  - New `IX_ActivityLog_ResourceId` for the user's activity tab (`SubjectFilterMode.Any` / `Resource`) and the resource filter.
  - New `IX_ActivityLog_SessionId`, `IX_ActivityLog_ActionName` and `IX_ActivityLog_Review` for the matching list filters. `IX_ActivityLog_Review` is intentionally not filtered, because the flag is sent as a query parameter.
- The indexes are part of the EF Core mapping (`DbActivityLogEntryMap`) for both SQL Server and PostgreSQL. New databases created by `EnsureCreated()` get them automatically. **Existing databases** need an EF Core migration for the host's `ActivityLogDbContext`, or the scripts below.

SQL Server (safe to run more than once):
```tsql
-- 1) Make [IX_ActivityLog_CreatedAt] covering for the outcome and resource type filters.
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes AS i
    JOIN sys.index_columns AS ic ON ic.[object_id] = i.[object_id] AND ic.index_id = i.index_id AND ic.is_included_column = 1
    JOIN sys.columns AS c ON c.[object_id] = ic.[object_id] AND c.column_id = ic.column_id
    WHERE i.[object_id] = OBJECT_ID(N'[auth].[ActivityLog]') AND i.[name] = N'IX_ActivityLog_CreatedAt' AND c.[name] = N'ResourceType'
)
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_ActivityLog_CreatedAt' AND [object_id] = OBJECT_ID(N'[auth].[ActivityLog]'))
        CREATE NONCLUSTERED INDEX [IX_ActivityLog_CreatedAt]
            ON [auth].[ActivityLog]([CreatedAt] ASC)
            INCLUDE ([Succeeded], [ResourceType])
            WITH (DROP_EXISTING = ON);
    ELSE
        CREATE NONCLUSTERED INDEX [IX_ActivityLog_CreatedAt]
            ON [auth].[ActivityLog]([CreatedAt] ASC)
            INCLUDE ([Succeeded], [ResourceType]);
END
GO

-- 2) Indexes for the user's activity tab and the remaining list filters.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_ActivityLog_ResourceId' AND [object_id] = OBJECT_ID(N'[auth].[ActivityLog]'))
    CREATE NONCLUSTERED INDEX [IX_ActivityLog_ResourceId] ON [auth].[ActivityLog]([ResourceId] ASC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_ActivityLog_SessionId' AND [object_id] = OBJECT_ID(N'[auth].[ActivityLog]'))
    CREATE NONCLUSTERED INDEX [IX_ActivityLog_SessionId] ON [auth].[ActivityLog]([SessionId] ASC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_ActivityLog_ActionName' AND [object_id] = OBJECT_ID(N'[auth].[ActivityLog]'))
    CREATE NONCLUSTERED INDEX [IX_ActivityLog_ActionName] ON [auth].[ActivityLog]([ActionName] ASC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_ActivityLog_Review' AND [object_id] = OBJECT_ID(N'[auth].[ActivityLog]'))
    CREATE NONCLUSTERED INDEX [IX_ActivityLog_Review] ON [auth].[ActivityLog]([Review] ASC);
GO
```
> `ActivityLog` tables tend to be large. Run the script off-peak, or add `ONLINE = ON` to the `WITH` options on Enterprise, Developer or Azure SQL.

PostgreSQL:
```sql
-- Run outside of a transaction block (CREATE/DROP INDEX CONCURRENTLY does not block writes).

-- 1) Make "IX_ActivityLog_CreatedAt" covering: build the new index, drop the old one and take its name.
CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_ActivityLog_CreatedAt_new"
    ON auth."ActivityLog" ("CreatedAt")
    INCLUDE ("Succeeded", "ResourceType");
DROP INDEX CONCURRENTLY IF EXISTS auth."IX_ActivityLog_CreatedAt";
ALTER INDEX IF EXISTS auth."IX_ActivityLog_CreatedAt_new" RENAME TO "IX_ActivityLog_CreatedAt";

-- 2) Indexes for the user's activity tab and the remaining list filters.
CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_ActivityLog_ResourceId" ON auth."ActivityLog" ("ResourceId");
CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_ActivityLog_SessionId" ON auth."ActivityLog" ("SessionId");
CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_ActivityLog_ActionName" ON auth."ActivityLog" ("ActionName");
CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_ActivityLog_Review" ON auth."ActivityLog" ("Review");

ANALYZE auth."ActivityLog";
```
> Step 1 always rebuilds `IX_ActivityLog_CreatedAt`, so run it only once. If a concurrent build fails it leaves an invalid index behind (`SELECT indexrelid::regclass FROM pg_index WHERE NOT indisvalid;`). Drop it with `DROP INDEX CONCURRENTLY` and run the statement again.
> The scripts use the default `auth` schema. Adjust it if `ActivityLogOptions.DatabaseSchema` is configured differently.

## [8.67.0]
### Added
- Activity log severity (`Low = 0`, `Medium = 1`, `High = 2`), independent of the action outcome. The EF Core mapping adds a required integer `Severity` column with default `0` and an `IX_ActivityLog_Severity` index.
- Severity filtering, sorting, and badges in the Admin UI activity logs, including each user's activity tab.

**Existing databases:** apply an EF Core migration for the host's `ActivityLogDbContext`, or run the appropriate script below, before deploying this version. `ActivityStoreSetup()` uses `EnsureCreated()` and does not update existing tables. New databases receive the column and index automatically.

SQL Server (safe to run more than once):
```tsql
IF COL_LENGTH(N'auth.ActivityLog', N'Severity') IS NULL
BEGIN
    ALTER TABLE [auth].[ActivityLog]
        ADD [Severity] int NOT NULL
            CONSTRAINT [DF_ActivityLog_Severity] DEFAULT (0) WITH VALUES;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE [object_id] = OBJECT_ID(N'[auth].[ActivityLog]')
        AND [name] = N'IX_ActivityLog_Severity'
)
BEGIN
    CREATE INDEX [IX_ActivityLog_Severity]
        ON [auth].[ActivityLog] ([Severity]);
END
GO
```

PostgreSQL (safe to run more than once):
```sql
ALTER TABLE auth."ActivityLog"
    ADD COLUMN IF NOT EXISTS "Severity" integer NOT NULL DEFAULT 0;

CREATE INDEX IF NOT EXISTS "IX_ActivityLog_Severity"
    ON auth."ActivityLog" ("Severity");
```

The scripts use the default `auth` schema; adjust it if `ActivityLogOptions.DatabaseSchema` is configured differently. Existing rows initially become `Low`. Schedule the update off-peak for large tables because adding the column and building the index can block writes.

**Backfill Identity event severities (SQL Server):** after adding the column, run the script below to align historical entries with `IdentityEventsActivityLogConverter`. It updates only mismatches, including manually changed severities for known events, and leaves unknown event types and other columns unchanged. Password-reset request severity is determined by `Succeeded`. Back up the database and schedule the backfill off-peak, as it can block writes on large tables. This backfill is SQL Server-specific; the PostgreSQL script above only updates the schema.

```tsql
-- Backfill existing Identity activity logs to match IdentityEventsActivityLogConverter.
-- Run against the Identity SQL Server database after applying the EF schema migration
-- that adds Severity. Back up the database before running this script.
-- If ActivityLogOptions.DatabaseSchema is customized, replace [auth] below.
-- Known events are aligned even if their severity was manually changed; unknown events
-- and all other columns are left unchanged. Rerunning the script updates only mismatches.
-- ActivityLogSeverity: Low = 0, Medium = 1, High = 2.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'[auth].[ActivityLog]', N'U') IS NULL
    THROW 50000, 'The [auth].[ActivityLog] table does not exist. Check the database and configured schema.', 1;

IF COL_LENGTH(N'[auth].[ActivityLog]', N'Severity') IS NULL
    THROW 50001, 'Apply the EF schema migration that adds ActivityLog.Severity before running this script.', 1;

DECLARE @EventSeverity TABLE (
    [EventType] nvarchar(256) NOT NULL PRIMARY KEY,
    [Severity] int NOT NULL
);

INSERT INTO @EventSeverity ([EventType], [Severity])
VALUES
    -- User events
    (N'UserCreatedEvent', 1),
    (N'UserDeletedEvent', 2),
    (N'UserBlockedEvent', 2),
    (N'UserUnBlockedEvent', 2),
    (N'UserUpdatedEvent', 1),
    (N'UserRolesChangedEvent', 2),
    (N'UserNameChangedEvent', 1),
    (N'UserEmailChangedEvent', 2),
    (N'AccountLockedEvent', 1),
    (N'ResetActionCounterEvent', 1),
    (N'ResetMfaEvent', 2),

    -- Administrative events
    (N'UserClaimAddedEvent', 2),
    (N'UserClaimUpdatedEvent', 2),
    (N'UserClaimDeletedEvent', 2),
    (N'UserApplicationAccessRevokedEvent', 2),
    (N'UserAllApplicationAccessRevokedEvent', 2),
    (N'UserPasswordRemovedEvent', 2),
    (N'RoleCreatedEvent', 1),
    (N'RoleUpdatedEvent', 0),
    (N'RoleDeletedEvent', 2),
    (N'ClaimTypeCreatedEvent', 0),
    (N'ClaimTypeUpdatedEvent', 0),
    (N'ClaimTypeDeletedEvent', 1),
    (N'ClientSecretAddedEvent', 2),
    (N'ClientSecretDeletedEvent', 2),
    (N'ClientThemeUpdatedEvent', 0),
    (N'IdentityResourceCreatedEvent', 1),
    (N'IdentityResourceUpdatedEvent', 0),
    (N'IdentityResourceClaimAddedEvent', 1),
    (N'IdentityResourceClaimDeletedEvent', 1),
    (N'IdentityResourceDeletedEvent', 1),
    (N'ApiResourceCreatedEvent', 1),
    (N'ApiResourceUpdatedEvent', 0),
    (N'ApiResourceDeletedEvent', 2),
    (N'ApiResourceClaimAddedEvent', 1),
    (N'ApiResourceClaimDeletedEvent', 1),
    (N'ApiResourceSecretAddedEvent', 2),
    (N'ApiResourceSecretDeletedEvent', 2),
    (N'ApiResourceScopeAddedEvent', 1),
    (N'ApiResourceScopeUpdatedEvent', 1),
    (N'ApiResourceScopeDeletedEvent', 1),
    (N'ApiResourceScopeClaimAddedEvent', 1),
    (N'ApiResourceScopeClaimDeletedEvent', 1),
    (N'ApiScopeCreatedEvent', 1),
    (N'ApiScopeUpdatedEvent', 0),
    (N'ApiScopeDeletedEvent', 1),
    (N'ApiScopeClaimAddedEvent', 1),
    (N'ApiScopeClaimDeletedEvent', 1),
    (N'SettingCreatedEvent', 1),
    (N'SettingUpdatedEvent', 1),
    (N'SettingDeletedEvent', 1),
    (N'SettingsImportedEvent', 1),
    (N'SettingsReplacedEvent', 1),

    -- User blacklist events
    (N'PhoneBlacklistedBlockedEvent', 1),
    (N'EmailBlacklistedBlockedEvent', 1),

    -- Authentication events (PasswordResetRequestEvent is handled separately below)
    (N'PasswordSetEvent', 2),
    (N'PasswordChangedEvent', 1),
    (N'TwoFactorPreferenceChangedEvent', 2),
    (N'EmailConfirmedEvent', 0),
    (N'PhoneNumberConfirmedEvent', 0),
    (N'UserRequestForEmailConfirmationEvent', 0),

    -- Device events
    (N'DeviceCreatedEvent', 1),
    (N'DeviceUpdatedEvent', 1),
    (N'DeviceDeletedEvent', 1),
    (N'DeviceTrustRequestedEvent', 2),

    -- Client events
    (N'ClientCreatedEvent', 2),
    (N'ClientUpdatedEvent', 2),
    (N'ClientDeletedEvent', 1);

DECLARE @FixedSeverityRows int;
DECLARE @PasswordResetRows int;

BEGIN TRY
    BEGIN TRANSACTION;

    UPDATE logEntry
    SET [Severity] = mapping.[Severity]
    FROM [auth].[ActivityLog] AS logEntry
    INNER JOIN @EventSeverity AS mapping ON mapping.[EventType] = logEntry.[EventType]
    WHERE logEntry.[Severity] <> mapping.[Severity] OR logEntry.[Severity] IS NULL;

    SET @FixedSeverityRows = @@ROWCOUNT;

    -- The converter assigns Low for successful requests and Medium for failed requests.
    UPDATE [auth].[ActivityLog]
    SET [Severity] = CASE WHEN [Succeeded] = 1 THEN 0 ELSE 1 END
    WHERE [EventType] = N'PasswordResetRequestEvent'
      AND ([Severity] <> CASE WHEN [Succeeded] = 1 THEN 0 ELSE 1 END OR [Severity] IS NULL);

    SET @PasswordResetRows = @@ROWCOUNT;

    COMMIT TRANSACTION;

    SELECT @FixedSeverityRows AS [FixedSeverityRowsUpdated],
           @PasswordResetRows AS [PasswordResetRowsUpdated];
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
```

## [8.62.0]

### Fixed
- The activity log cleanup (`IActivityLogStore.Cleanup`) now works on PostgreSQL. It used `EF.Functions.DateDiffDay`, which only SQL Server can translate. The query is now chosen by `Database.ProviderName`: SQL Server keeps `DATEDIFF(day, ...)`, and PostgreSQL compares `CreatedAt` with a UTC midnight cutoff. Both delete the same rows.
