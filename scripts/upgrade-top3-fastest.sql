USE [QuizBeeDb];
GO

IF COL_LENGTH(N'dbo.Quizzes', N'QuestionWinnerAnnouncementMode') IS NULL
BEGIN
    ALTER TABLE [dbo].[Quizzes]
        ADD [QuestionWinnerAnnouncementMode] int NOT NULL
            CONSTRAINT [DF_Quizzes_QuestionWinnerAnnouncementMode] DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.Quizzes', N'LeaderboardAnnouncementMode') IS NULL
BEGIN
    ALTER TABLE [dbo].[Quizzes]
        ADD [LeaderboardAnnouncementMode] int NOT NULL
            CONSTRAINT [DF_Quizzes_LeaderboardAnnouncementMode] DEFAULT (0);
END;
GO

IF COL_LENGTH(N'dbo.Quizzes', N'PresentationScoreboardEnabled') IS NULL
BEGIN
    ALTER TABLE [dbo].[Quizzes]
        ADD [PresentationScoreboardEnabled] bit NOT NULL
            CONSTRAINT [DF_Quizzes_PresentationScoreboardEnabled] DEFAULT (1);
END;
GO

IF COL_LENGTH(N'dbo.LiveSessions', N'IsScoreboardVisible') IS NULL
BEGIN
    ALTER TABLE [dbo].[LiveSessions]
        ADD [IsScoreboardVisible] bit NOT NULL
            CONSTRAINT [DF_LiveSessions_IsScoreboardVisible] DEFAULT (0);
END;
GO

IF OBJECT_ID(N'dbo.LiveQuestionResults', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[LiveQuestionResults]
    (
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_LiveQuestionResults] PRIMARY KEY,
        [LiveSessionId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [RevealStatus] int NOT NULL CONSTRAINT [DF_LiveQuestionResults_RevealStatus] DEFAULT (0),
        [CorrectAnswerCount] int NOT NULL CONSTRAINT [DF_LiveQuestionResults_CorrectAnswerCount] DEFAULT (0),
        [RevealedAtUtc] datetime2 NULL,
        CONSTRAINT [FK_LiveQuestionResults_LiveSessions_LiveSessionId]
            FOREIGN KEY ([LiveSessionId]) REFERENCES [dbo].[LiveSessions] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_LiveQuestionResults_Questions_QuestionId]
            FOREIGN KEY ([QuestionId]) REFERENCES [dbo].[Questions] ([Id])
    );
    CREATE UNIQUE INDEX [IX_LiveQuestionResults_LiveSessionId_QuestionId]
        ON [dbo].[LiveQuestionResults] ([LiveSessionId], [QuestionId]);
END;
GO

IF OBJECT_ID(N'dbo.QuestionWinnerPlacements', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[QuestionWinnerPlacements]
    (
        [Id] int IDENTITY(1,1) NOT NULL CONSTRAINT [PK_QuestionWinnerPlacements] PRIMARY KEY,
        [LiveQuestionResultId] int NOT NULL,
        [ParticipantId] int NOT NULL,
        [SubmittedAnswerId] int NOT NULL,
        [Placement] int NOT NULL,
        [ResponseMilliseconds] int NOT NULL,
        CONSTRAINT [FK_QuestionWinnerPlacements_LiveQuestionResults_LiveQuestionResultId]
            FOREIGN KEY ([LiveQuestionResultId]) REFERENCES [dbo].[LiveQuestionResults] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_QuestionWinnerPlacements_Participants_ParticipantId]
            FOREIGN KEY ([ParticipantId]) REFERENCES [dbo].[Participants] ([Id]),
        CONSTRAINT [FK_QuestionWinnerPlacements_SubmittedAnswers_SubmittedAnswerId]
            FOREIGN KEY ([SubmittedAnswerId]) REFERENCES [dbo].[SubmittedAnswers] ([Id])
    );
    CREATE UNIQUE INDEX [IX_QuestionWinnerPlacements_LiveQuestionResultId_Placement]
        ON [dbo].[QuestionWinnerPlacements] ([LiveQuestionResultId], [Placement]);
    CREATE UNIQUE INDEX [IX_QuestionWinnerPlacements_SubmittedAnswerId]
        ON [dbo].[QuestionWinnerPlacements] ([SubmittedAnswerId]);
END;
GO
