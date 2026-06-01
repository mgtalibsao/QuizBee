SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @QuizId int = 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Quizzes WHERE Id = @QuizId)
    THROW 50001, 'Quiz ID 1 was not found.', 1;

UPDATE dbo.Quizzes
SET Title = N'IT Quiz',
    Description = N'Beginner-friendly quiz covering basic computer hardware, networking, software, storage, troubleshooting, and online safety.'
WHERE Id = @QuizId;

DECLARE @ExistingQuestionId int =
(
    SELECT TOP (1) Id
    FROM dbo.Questions
    WHERE QuizId = @QuizId
    ORDER BY SortOrder, Id
);

IF @ExistingQuestionId IS NULL
BEGIN
    INSERT dbo.Questions (QuizId, Text, ImagePath, SortOrder, TimerSeconds, BasePoints)
    VALUES (@QuizId, N'Which component is often called the brain of the computer?', NULL, 1, 20, 1000);

    SET @ExistingQuestionId = SCOPE_IDENTITY();
END
ELSE
BEGIN
    UPDATE dbo.Questions
    SET Text = N'Which component is often called the brain of the computer?',
        ImagePath = NULL,
        SortOrder = 1,
        TimerSeconds = 20,
        BasePoints = 1000
    WHERE Id = @ExistingQuestionId;
END;

DECLARE @Questions TABLE
(
    SortOrder int NOT NULL,
    Text nvarchar(500) NOT NULL,
    ImagePath nvarchar(260) NULL,
    TimerSeconds int NOT NULL,
    BasePoints int NOT NULL
);

INSERT @Questions (SortOrder, Text, ImagePath, TimerSeconds, BasePoints)
VALUES
    (2, N'Does HTTPS help protect data sent between your browser and a website?', NULL, 15, 1000),
    (3, N'Guess the image: Which computer input device is shown?', N'/images/quiz/keyboard.svg', 20, 1000),
    (4, N'Which file extension is commonly used for a Microsoft Excel workbook?', NULL, 20, 1000),
    (5, N'Guess the image: What is this Ethernet cable commonly used for?', N'/images/quiz/ethernet-cable.svg', 20, 1000),
    (6, N'Which password is the strongest?', NULL, 20, 1000),
    (7, N'Guess the image: Which portable storage device is shown?', N'/images/quiz/usb-drive.svg', 20, 1000),
    (8, N'What should you try first when an application stops responding?', NULL, 20, 1000),
    (9, N'Is it safe to open an unexpected email attachment from an unknown sender?', NULL, 15, 1000),
    (10, N'Which operating system is developed by Microsoft?', NULL, 20, 1000);

INSERT dbo.Questions (QuizId, Text, ImagePath, SortOrder, TimerSeconds, BasePoints)
SELECT @QuizId, source.Text, source.ImagePath, source.SortOrder, source.TimerSeconds, source.BasePoints
FROM @Questions source
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.Questions existing
    WHERE existing.QuizId = @QuizId AND existing.Text = source.Text
);

UPDATE question
SET question.ImagePath = source.ImagePath,
    question.SortOrder = source.SortOrder,
    question.TimerSeconds = source.TimerSeconds,
    question.BasePoints = source.BasePoints
FROM dbo.Questions question
INNER JOIN @Questions source ON source.Text = question.Text
WHERE question.QuizId = @QuizId;

DECLARE @Options TABLE
(
    QuestionSortOrder int NOT NULL,
    OptionSortOrder int NOT NULL,
    Text nvarchar(240) NOT NULL,
    IsCorrect bit NOT NULL
);

INSERT @Options (QuestionSortOrder, OptionSortOrder, Text, IsCorrect)
VALUES
    (1, 1, N'CPU', 1),
    (1, 2, N'Monitor', 0),
    (1, 3, N'Keyboard', 0),
    (1, 4, N'Printer', 0),
    (2, 1, N'Yes', 1),
    (2, 2, N'No', 0),
    (3, 1, N'Keyboard', 1),
    (3, 2, N'Monitor', 0),
    (3, 3, N'Mouse', 0),
    (3, 4, N'Speaker', 0),
    (4, 1, N'.xlsx', 1),
    (4, 2, N'.jpg', 0),
    (4, 3, N'.mp3', 0),
    (4, 4, N'.exe', 0),
    (5, 1, N'Connecting a device to a wired network', 1),
    (5, 2, N'Charging a mobile phone', 0),
    (5, 3, N'Printing a paper document', 0),
    (6, 1, N'password123', 0),
    (6, 2, N'Admin2026', 0),
    (6, 3, N'Tmc!7River#Cloud92', 1),
    (6, 4, N'12345678', 0),
    (7, 1, N'USB flash drive', 1),
    (7, 2, N'Graphics card', 0),
    (7, 3, N'Webcam', 0),
    (7, 4, N'Router', 0),
    (8, 1, N'Close and reopen the application', 1),
    (8, 2, N'Delete all personal files', 0),
    (8, 3, N'Replace the monitor', 0),
    (9, 1, N'Yes', 0),
    (9, 2, N'No', 1),
    (10, 1, N'Windows', 1),
    (10, 2, N'Android', 0),
    (10, 3, N'iOS', 0),
    (10, 4, N'Ubuntu', 0);

DECLARE @QuestionId int;
DECLARE @QuestionSortOrder int;

DECLARE question_cursor CURSOR LOCAL FAST_FORWARD FOR
SELECT Id, SortOrder
FROM dbo.Questions
WHERE QuizId = @QuizId AND SortOrder BETWEEN 1 AND 10
ORDER BY SortOrder;

OPEN question_cursor;
FETCH NEXT FROM question_cursor INTO @QuestionId, @QuestionSortOrder;

WHILE @@FETCH_STATUS = 0
BEGIN
    UPDATE option_row
    SET option_row.Text = source.Text,
        option_row.IsCorrect = source.IsCorrect,
        option_row.SortOrder = source.OptionSortOrder,
        option_row.IsArchived = 0
    FROM dbo.AnswerOptions option_row
    INNER JOIN @Options source
        ON source.QuestionSortOrder = @QuestionSortOrder
       AND source.OptionSortOrder = option_row.SortOrder
    WHERE option_row.QuestionId = @QuestionId;

    INSERT dbo.AnswerOptions (QuestionId, Text, IsCorrect, SortOrder, IsArchived)
    SELECT @QuestionId, source.Text, source.IsCorrect, source.OptionSortOrder, 0
    FROM @Options source
    WHERE source.QuestionSortOrder = @QuestionSortOrder
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.AnswerOptions existing
          WHERE existing.QuestionId = @QuestionId
            AND existing.SortOrder = source.OptionSortOrder
      );

    UPDATE option_row
    SET IsArchived = 1
    FROM dbo.AnswerOptions option_row
    WHERE option_row.QuestionId = @QuestionId
      AND NOT EXISTS
      (
          SELECT 1
          FROM @Options source
          WHERE source.QuestionSortOrder = @QuestionSortOrder
            AND source.OptionSortOrder = option_row.SortOrder
      );

    FETCH NEXT FROM question_cursor INTO @QuestionId, @QuestionSortOrder;
END;

CLOSE question_cursor;
DEALLOCATE question_cursor;

COMMIT TRANSACTION;
