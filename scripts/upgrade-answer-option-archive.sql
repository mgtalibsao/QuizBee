USE [QuizBeeDb];
GO

IF COL_LENGTH(N'dbo.AnswerOptions', N'IsArchived') IS NULL
BEGIN
    ALTER TABLE [dbo].[AnswerOptions]
        ADD [IsArchived] bit NOT NULL
            CONSTRAINT [DF_AnswerOptions_IsArchived] DEFAULT (0);
END;
GO
