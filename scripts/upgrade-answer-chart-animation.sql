USE [QuizBeeDb];
GO

IF COL_LENGTH(N'dbo.Quizzes', N'ShowAnswerDistributionChart') IS NULL
    ALTER TABLE dbo.Quizzes ADD ShowAnswerDistributionChart bit NOT NULL CONSTRAINT DF_Quizzes_ShowAnswerDistributionChart DEFAULT (1);
IF COL_LENGTH(N'dbo.Quizzes', N'WinnerRevealAnimation') IS NULL
    ALTER TABLE dbo.Quizzes ADD WinnerRevealAnimation int NOT NULL CONSTRAINT DF_Quizzes_WinnerRevealAnimation DEFAULT (0);
GO

IF COL_LENGTH(N'dbo.LiveSessions', N'ShowAnswerDistributionChart') IS NULL
    ALTER TABLE dbo.LiveSessions ADD ShowAnswerDistributionChart bit NOT NULL CONSTRAINT DF_LiveSessions_ShowAnswerDistributionChart DEFAULT (1);
IF COL_LENGTH(N'dbo.LiveSessions', N'IsAnswerChartVisible') IS NULL
    ALTER TABLE dbo.LiveSessions ADD IsAnswerChartVisible bit NOT NULL CONSTRAINT DF_LiveSessions_IsAnswerChartVisible DEFAULT (0);
IF COL_LENGTH(N'dbo.LiveSessions', N'WinnerRevealAnimation') IS NULL
    ALTER TABLE dbo.LiveSessions ADD WinnerRevealAnimation int NOT NULL CONSTRAINT DF_LiveSessions_WinnerRevealAnimation DEFAULT (0);
GO

UPDATE session
SET ShowAnswerDistributionChart = quiz.ShowAnswerDistributionChart,
    WinnerRevealAnimation = quiz.WinnerRevealAnimation
FROM dbo.LiveSessions session
JOIN dbo.Quizzes quiz ON quiz.Id = session.QuizId;
GO
