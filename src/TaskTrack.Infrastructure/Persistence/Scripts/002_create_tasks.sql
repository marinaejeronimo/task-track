IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = N'Tasks' AND schema_id = SCHEMA_ID(N'dbo'))
    CREATE TABLE dbo.Tasks
    (
        Id          UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Tasks PRIMARY KEY,
        UserId      UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_Tasks_Users REFERENCES dbo.Users (Id) ON DELETE CASCADE,
        Title       NVARCHAR(100)    NOT NULL,
        Description NVARCHAR(1000)   NULL,
        DueDate     DATE             NULL,
        -- 0 = Todo, 1 = InProgress, 2 = Done
        Status      TINYINT          NOT NULL CONSTRAINT CK_Tasks_Status CHECK (Status IN (0, 1, 2)),
        INDEX IX_Tasks_UserId NONCLUSTERED (UserId)
    );
