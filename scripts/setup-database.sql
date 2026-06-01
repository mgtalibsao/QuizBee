USE [master];
GO

IF DB_ID(N'QuizBeeDb') IS NULL
BEGIN
    CREATE DATABASE [QuizBeeDb];
END;
GO

/*
The application identity needs permission to create and update its schema.
Replace THEMEDICALCITY\mgtalibsao with the Windows account used to run the
application before running this script in another environment.
*/
IF SUSER_ID(N'THEMEDICALCITY\mgtalibsao') IS NULL
BEGIN
    CREATE LOGIN [THEMEDICALCITY\mgtalibsao] FROM WINDOWS;
END;
GO

USE [QuizBeeDb];
GO

IF USER_ID(N'THEMEDICALCITY\mgtalibsao') IS NULL
BEGIN
    CREATE USER [THEMEDICALCITY\mgtalibsao] FOR LOGIN [THEMEDICALCITY\mgtalibsao];
END;
GO

ALTER ROLE [db_owner] ADD MEMBER [THEMEDICALCITY\mgtalibsao];
GO

/*
Run the application once with Database__Initialize=true after creating the
database. Entity Framework Core will create the tables, relationships, and
unique indexes from AppDbContext. Set Database__Initialize=false afterward
for the normal production configuration.
*/
