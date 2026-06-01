USE [QuizBeeDb];
GO

IF COL_LENGTH(N'dbo.Quizzes', N'AutomaticallyAdvanceAfterTimeout') IS NULL
BEGIN
    ALTER TABLE [dbo].[Quizzes]
        ADD [AutomaticallyAdvanceAfterTimeout] bit NOT NULL
            CONSTRAINT [DF_Quizzes_AutomaticallyAdvanceAfterTimeout] DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.Quizzes', N'AutoAdvanceDelaySeconds') IS NULL
BEGIN
    ALTER TABLE [dbo].[Quizzes]
        ADD [AutoAdvanceDelaySeconds] int NOT NULL
            CONSTRAINT [DF_Quizzes_AutoAdvanceDelaySeconds] DEFAULT (5);
END;
GO

IF COL_LENGTH(N'dbo.LiveSessions', N'IsAutoAdvancePaused') IS NULL
BEGIN
    ALTER TABLE [dbo].[LiveSessions]
        ADD [IsAutoAdvancePaused] bit NOT NULL
            CONSTRAINT [DF_LiveSessions_IsAutoAdvancePaused] DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.LiveSessions', N'AutoAdvanceAtUtc') IS NULL
BEGIN
    ALTER TABLE [dbo].[LiveSessions]
        ADD [AutoAdvanceAtUtc] datetime2 NULL;
END;
GO
