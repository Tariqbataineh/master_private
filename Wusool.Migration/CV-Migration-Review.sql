BEGIN TRANSACTION;
CREATE TABLE [PrivateStoredFiles] (
    [StorageKey] varchar(32) NOT NULL,
    [Content] varbinary(max) NOT NULL,
    [Sha256] binary(32) NOT NULL,
    [Size] bigint NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [IsConfirmed] bit NOT NULL,
    CONSTRAINT [PK_PrivateStoredFiles] PRIMARY KEY ([StorageKey])
);

CREATE INDEX [IX_PrivateStoredFiles_IsConfirmed] ON [PrivateStoredFiles] ([IsConfirmed]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261110120000_AddPrivateStoredFilesSql', N'10.0.12');

COMMIT;
GO

