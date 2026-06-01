USE [QuizBeeDb];
GO

IF COL_LENGTH(N'dbo.Quizzes', N'ScoringMode') IS NULL
    ALTER TABLE dbo.Quizzes ADD ScoringMode int NOT NULL CONSTRAINT DF_Quizzes_ScoringMode DEFAULT (0);
IF COL_LENGTH(N'dbo.Quizzes', N'AllowDuplicateNicknames') IS NULL
    ALTER TABLE dbo.Quizzes ADD AllowDuplicateNicknames bit NOT NULL CONSTRAINT DF_Quizzes_AllowDuplicateNicknames DEFAULT (0);
IF COL_LENGTH(N'dbo.Quizzes', N'AllowLateJoining') IS NULL
    ALTER TABLE dbo.Quizzes ADD AllowLateJoining bit NOT NULL CONSTRAINT DF_Quizzes_AllowLateJoining DEFAULT (1);
IF COL_LENGTH(N'dbo.Quizzes', N'MaximumGuestCount') IS NULL
    ALTER TABLE dbo.Quizzes ADD MaximumGuestCount int NOT NULL CONSTRAINT DF_Quizzes_MaximumGuestCount DEFAULT (200);
IF COL_LENGTH(N'dbo.Quizzes', N'ShowParticipantListOnDisplay') IS NULL
    ALTER TABLE dbo.Quizzes ADD ShowParticipantListOnDisplay bit NOT NULL CONSTRAINT DF_Quizzes_ShowParticipantListOnDisplay DEFAULT (1);
IF COL_LENGTH(N'dbo.Quizzes', N'ShowCorrectAnswerFeedback') IS NULL
    ALTER TABLE dbo.Quizzes ADD ShowCorrectAnswerFeedback bit NOT NULL CONSTRAINT DF_Quizzes_ShowCorrectAnswerFeedback DEFAULT (1);
IF COL_LENGTH(N'dbo.Quizzes', N'GuestQuestionDisplayMode') IS NULL
    ALTER TABLE dbo.Quizzes ADD GuestQuestionDisplayMode int NOT NULL CONSTRAINT DF_Quizzes_GuestQuestionDisplayMode DEFAULT (0);
IF COL_LENGTH(N'dbo.Quizzes', N'ShuffleQuestionOrder') IS NULL
    ALTER TABLE dbo.Quizzes ADD ShuffleQuestionOrder bit NOT NULL CONSTRAINT DF_Quizzes_ShuffleQuestionOrder DEFAULT (0);
IF COL_LENGTH(N'dbo.Quizzes', N'ShuffleAnswerOptions') IS NULL
    ALTER TABLE dbo.Quizzes ADD ShuffleAnswerOptions bit NOT NULL CONSTRAINT DF_Quizzes_ShuffleAnswerOptions DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.LiveSessions', N'QuestionWinnerAnnouncementMode') IS NULL
    ALTER TABLE dbo.LiveSessions ADD QuestionWinnerAnnouncementMode int NOT NULL CONSTRAINT DF_LiveSessions_QuestionWinnerAnnouncementMode DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'LeaderboardAnnouncementMode') IS NULL
    ALTER TABLE dbo.LiveSessions ADD LeaderboardAnnouncementMode int NOT NULL CONSTRAINT DF_LiveSessions_LeaderboardAnnouncementMode DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'PresentationScoreboardEnabled') IS NULL
    ALTER TABLE dbo.LiveSessions ADD PresentationScoreboardEnabled bit NOT NULL CONSTRAINT DF_LiveSessions_PresentationScoreboardEnabled DEFAULT (1);
IF COL_LENGTH(N'dbo.LiveSessions', N'AutomaticallyAdvanceAfterTimeout') IS NULL
    ALTER TABLE dbo.LiveSessions ADD AutomaticallyAdvanceAfterTimeout bit NOT NULL CONSTRAINT DF_LiveSessions_AutomaticallyAdvanceAfterTimeout DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'AutoAdvanceDelaySeconds') IS NULL
    ALTER TABLE dbo.LiveSessions ADD AutoAdvanceDelaySeconds int NOT NULL CONSTRAINT DF_LiveSessions_AutoAdvanceDelaySeconds DEFAULT (5);
IF COL_LENGTH(N'dbo.LiveSessions', N'ScoringMode') IS NULL
    ALTER TABLE dbo.LiveSessions ADD ScoringMode int NOT NULL CONSTRAINT DF_LiveSessions_ScoringMode DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'AllowDuplicateNicknames') IS NULL
    ALTER TABLE dbo.LiveSessions ADD AllowDuplicateNicknames bit NOT NULL CONSTRAINT DF_LiveSessions_AllowDuplicateNicknames DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'AllowLateJoining') IS NULL
    ALTER TABLE dbo.LiveSessions ADD AllowLateJoining bit NOT NULL CONSTRAINT DF_LiveSessions_AllowLateJoining DEFAULT (1);
IF COL_LENGTH(N'dbo.LiveSessions', N'MaximumGuestCount') IS NULL
    ALTER TABLE dbo.LiveSessions ADD MaximumGuestCount int NOT NULL CONSTRAINT DF_LiveSessions_MaximumGuestCount DEFAULT (200);
IF COL_LENGTH(N'dbo.LiveSessions', N'ShowParticipantListOnDisplay') IS NULL
    ALTER TABLE dbo.LiveSessions ADD ShowParticipantListOnDisplay bit NOT NULL CONSTRAINT DF_LiveSessions_ShowParticipantListOnDisplay DEFAULT (1);
IF COL_LENGTH(N'dbo.LiveSessions', N'ShowCorrectAnswerFeedback') IS NULL
    ALTER TABLE dbo.LiveSessions ADD ShowCorrectAnswerFeedback bit NOT NULL CONSTRAINT DF_LiveSessions_ShowCorrectAnswerFeedback DEFAULT (1);
IF COL_LENGTH(N'dbo.LiveSessions', N'GuestQuestionDisplayMode') IS NULL
    ALTER TABLE dbo.LiveSessions ADD GuestQuestionDisplayMode int NOT NULL CONSTRAINT DF_LiveSessions_GuestQuestionDisplayMode DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'ShuffleAnswerOptions') IS NULL
    ALTER TABLE dbo.LiveSessions ADD ShuffleAnswerOptions bit NOT NULL CONSTRAINT DF_LiveSessions_ShuffleAnswerOptions DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'QuestionOrderCsv') IS NULL
    ALTER TABLE dbo.LiveSessions ADD QuestionOrderCsv nvarchar(4000) NULL;
GO

UPDATE session
SET QuestionWinnerAnnouncementMode = quiz.QuestionWinnerAnnouncementMode,
    LeaderboardAnnouncementMode = quiz.LeaderboardAnnouncementMode,
    PresentationScoreboardEnabled = quiz.PresentationScoreboardEnabled,
    AutomaticallyAdvanceAfterTimeout = quiz.AutomaticallyAdvanceAfterTimeout,
    AutoAdvanceDelaySeconds = quiz.AutoAdvanceDelaySeconds,
    ScoringMode = quiz.ScoringMode,
    AllowDuplicateNicknames = quiz.AllowDuplicateNicknames,
    AllowLateJoining = quiz.AllowLateJoining,
    MaximumGuestCount = quiz.MaximumGuestCount,
    ShowParticipantListOnDisplay = quiz.ShowParticipantListOnDisplay,
    ShowCorrectAnswerFeedback = quiz.ShowCorrectAnswerFeedback,
    GuestQuestionDisplayMode = quiz.GuestQuestionDisplayMode,
    ShuffleAnswerOptions = quiz.ShuffleAnswerOptions
FROM dbo.LiveSessions session
JOIN dbo.Quizzes quiz ON quiz.Id = session.QuizId
WHERE session.QuestionOrderCsv IS NULL;
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Participants') AND name = N'IX_Participants_LiveSessionId_Nickname')
    DROP INDEX IX_Participants_LiveSessionId_Nickname ON dbo.Participants;
GO
CREATE INDEX IX_Participants_LiveSessionId_Nickname ON dbo.Participants (LiveSessionId, Nickname);
GO
