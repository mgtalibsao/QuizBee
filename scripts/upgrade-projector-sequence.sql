USE [QuizBeeDb];
GO

IF COL_LENGTH(N'dbo.Quizzes', N'AnswerDistributionDisplaySeconds') IS NULL
    ALTER TABLE dbo.Quizzes ADD AnswerDistributionDisplaySeconds int NOT NULL CONSTRAINT DF_Quizzes_AnswerDistributionDisplaySeconds DEFAULT (5);
IF COL_LENGTH(N'dbo.Quizzes', N'RoundWinnerDisplaySeconds') IS NULL
    ALTER TABLE dbo.Quizzes ADD RoundWinnerDisplaySeconds int NOT NULL CONSTRAINT DF_Quizzes_RoundWinnerDisplaySeconds DEFAULT (4);
IF COL_LENGTH(N'dbo.Quizzes', N'LeaderboardDisplaySeconds') IS NULL
    ALTER TABLE dbo.Quizzes ADD LeaderboardDisplaySeconds int NOT NULL CONSTRAINT DF_Quizzes_LeaderboardDisplaySeconds DEFAULT (5);
GO

IF COL_LENGTH(N'dbo.LiveSessions', N'AnswerDistributionDisplaySeconds') IS NULL
    ALTER TABLE dbo.LiveSessions ADD AnswerDistributionDisplaySeconds int NOT NULL CONSTRAINT DF_LiveSessions_AnswerDistributionDisplaySeconds DEFAULT (5);
IF COL_LENGTH(N'dbo.LiveSessions', N'RoundWinnerDisplaySeconds') IS NULL
    ALTER TABLE dbo.LiveSessions ADD RoundWinnerDisplaySeconds int NOT NULL CONSTRAINT DF_LiveSessions_RoundWinnerDisplaySeconds DEFAULT (4);
IF COL_LENGTH(N'dbo.LiveSessions', N'LeaderboardDisplaySeconds') IS NULL
    ALTER TABLE dbo.LiveSessions ADD LeaderboardDisplaySeconds int NOT NULL CONSTRAINT DF_LiveSessions_LeaderboardDisplaySeconds DEFAULT (5);
IF COL_LENGTH(N'dbo.LiveSessions', N'ProjectorPhase') IS NULL
    ALTER TABLE dbo.LiveSessions ADD ProjectorPhase int NOT NULL CONSTRAINT DF_LiveSessions_ProjectorPhase DEFAULT (0);
GO

UPDATE session
SET AnswerDistributionDisplaySeconds = quiz.AnswerDistributionDisplaySeconds,
    RoundWinnerDisplaySeconds = quiz.RoundWinnerDisplaySeconds,
    LeaderboardDisplaySeconds = quiz.LeaderboardDisplaySeconds,
    ProjectorPhase = CASE session.State
        WHEN 0 THEN 0
        WHEN 1 THEN 1
        WHEN 2 THEN 2
        WHEN 3 THEN 4
        WHEN 4 THEN 5
        ELSE session.ProjectorPhase
    END
FROM dbo.LiveSessions session
JOIN dbo.Quizzes quiz ON quiz.Id = session.QuizId;
GO
