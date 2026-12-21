IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = N'Users' AND schema_id = SCHEMA_ID(N'dbo'))
    CREATE TABLE dbo.Users
    (
        Id           UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        -- Case-insensitive collation, so the unique constraint ignores case on any server.
        Email        NVARCHAR(254) COLLATE Latin1_General_100_CI_AS NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
        Name         NVARCHAR(100) NOT NULL,
        PasswordHash NVARCHAR(256) NOT NULL
    );
