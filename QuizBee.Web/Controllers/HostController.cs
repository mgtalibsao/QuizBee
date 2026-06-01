using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizBee.Web.Data;
using QuizBee.Web.Models;
using QuizBee.Web.Services;
using QuizBee.Web.ViewModels;

namespace QuizBee.Web.Controllers;

[Authorize(Roles = "Admin,Host")]
[Route("host")]
public sealed class HostController(AppDbContext db, IGameService games, IImageStorage images, GuestUrlBuilder guestUrls) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await db.Quizzes.Include(x => x.Questions).OrderByDescending(x => x.CreatedAtUtc).ToListAsync());

    [HttpGet("quiz/create")]
    public IActionResult CreateQuiz() => View(new QuizFormViewModel());

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/create")]
    public async Task<IActionResult> CreateQuiz(QuizFormViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var quiz = new Quiz
        {
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            QuestionWinnerAnnouncementMode = model.QuestionWinnerAnnouncementMode,
            LeaderboardAnnouncementMode = model.LeaderboardAnnouncementMode,
            PresentationScoreboardEnabled = model.PresentationScoreboardEnabled,
            AutomaticallyAdvanceAfterTimeout = model.AutomaticallyAdvanceAfterTimeout,
            AutoAdvanceDelaySeconds = model.AutoAdvanceDelaySeconds,
            AnswerDistributionDisplaySeconds = model.AnswerDistributionDisplaySeconds,
            RoundWinnerDisplaySeconds = model.RoundWinnerDisplaySeconds,
            LeaderboardDisplaySeconds = model.LeaderboardDisplaySeconds,
            ScoringMode = model.ScoringMode,
            AllowDuplicateNicknames = model.AllowDuplicateNicknames,
            AllowLateJoining = model.AllowLateJoining,
            MaximumGuestCount = model.MaximumGuestCount,
            ShowParticipantListOnDisplay = model.ShowParticipantListOnDisplay,
            ShowCorrectAnswerFeedback = model.ShowCorrectAnswerFeedback,
            GuestQuestionDisplayMode = model.GuestQuestionDisplayMode,
            ShuffleQuestionOrder = model.ShuffleQuestionOrder,
            ShuffleAnswerOptions = model.ShuffleAnswerOptions,
            ShowAnswerDistributionChart = model.ShowAnswerDistributionChart,
            WinnerRevealAnimation = model.WinnerRevealAnimation
        };
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(EditQuiz), new { id = quiz.Id });
    }

    [HttpGet("quiz/{id:int}")]
    public async Task<IActionResult> EditQuiz(int id)
    {
        var quiz = await LoadQuizAsync(id);
        return quiz is null ? NotFound() : View(new QuizEditViewModel { Quiz = quiz });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{id:int}/details")]
    public async Task<IActionResult> UpdateQuiz(int id, QuizFormViewModel model)
    {
        var quiz = await db.Quizzes.FindAsync(id);
        if (quiz is null) return NotFound();
        if (!ModelState.IsValid)
        {
            var fullQuiz = await LoadQuizAsync(id);
            return View(nameof(EditQuiz), new QuizEditViewModel { Quiz = fullQuiz!, NewQuestion = new() });
        }
        quiz.Title = model.Title.Trim();
        quiz.Description = model.Description?.Trim();
        quiz.QuestionWinnerAnnouncementMode = model.QuestionWinnerAnnouncementMode;
        quiz.LeaderboardAnnouncementMode = model.LeaderboardAnnouncementMode;
        quiz.PresentationScoreboardEnabled = model.PresentationScoreboardEnabled;
        quiz.AutomaticallyAdvanceAfterTimeout = model.AutomaticallyAdvanceAfterTimeout;
        quiz.AutoAdvanceDelaySeconds = model.AutoAdvanceDelaySeconds;
        quiz.AnswerDistributionDisplaySeconds = model.AnswerDistributionDisplaySeconds;
        quiz.RoundWinnerDisplaySeconds = model.RoundWinnerDisplaySeconds;
        quiz.LeaderboardDisplaySeconds = model.LeaderboardDisplaySeconds;
        quiz.ScoringMode = model.ScoringMode;
        quiz.AllowDuplicateNicknames = model.AllowDuplicateNicknames;
        quiz.AllowLateJoining = model.AllowLateJoining;
        quiz.MaximumGuestCount = model.MaximumGuestCount;
        quiz.ShowParticipantListOnDisplay = model.ShowParticipantListOnDisplay;
        quiz.ShowCorrectAnswerFeedback = model.ShowCorrectAnswerFeedback;
        quiz.GuestQuestionDisplayMode = model.GuestQuestionDisplayMode;
        quiz.ShuffleQuestionOrder = model.ShuffleQuestionOrder;
        quiz.ShuffleAnswerOptions = model.ShuffleAnswerOptions;
        quiz.ShowAnswerDistributionChart = model.ShowAnswerDistributionChart;
        quiz.WinnerRevealAnimation = model.WinnerRevealAnimation;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(EditQuiz), new { id });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{id:int}/question")]
    public async Task<IActionResult> AddQuestion(int id, QuestionFormViewModel model)
    {
        var quiz = await LoadQuizAsync(id);
        if (quiz is null) return NotFound();
        var options = CleanOptions(model.Options);
        ValidateQuestion(model, options);
        if (!ModelState.IsValid) return View(nameof(EditQuiz), new QuizEditViewModel { Quiz = quiz, NewQuestion = model });

        string? imagePath;
        try { imagePath = await images.SaveQuestionImageAsync(model.Image); }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError("NewQuestion.Image", ex.Message);
            return View(nameof(EditQuiz), new QuizEditViewModel { Quiz = quiz, NewQuestion = model });
        }

        var question = CreateQuestion(model, options, quiz.Questions.Count, imagePath);
        question.QuizId = id;
        db.Questions.Add(question);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(EditQuiz), new { id });
    }

    [HttpGet("quiz/{quizId:int}/question/{questionId:int}")]
    public async Task<IActionResult> EditQuestion(int quizId, int questionId)
    {
        var question = await db.Questions.Include(x => x.Options).SingleOrDefaultAsync(x => x.Id == questionId && x.QuizId == quizId);
        if (question is null) return NotFound();
        return View(new QuestionFormViewModel
        {
            Id = question.Id,
            Text = question.Text,
            TimerSeconds = question.TimerSeconds,
            BasePoints = question.BasePoints,
            CorrectOptionIndex = question.Options.OrderBy(x => x.SortOrder).ToList().FindIndex(x => x.IsCorrect),
            Options = question.Options.OrderBy(x => x.SortOrder).Select(x => x.Text).Concat(["", "", "", ""]).Take(4).ToList(),
            ExistingImagePath = question.ImagePath
        });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{quizId:int}/question/{questionId:int}")]
    public async Task<IActionResult> EditQuestion(int quizId, int questionId, QuestionFormViewModel model)
    {
        var question = await db.Questions.Include(x => x.Options).SingleOrDefaultAsync(x => x.Id == questionId && x.QuizId == quizId);
        if (question is null) return NotFound();
        var options = CleanOptions(model.Options);
        ValidateQuestion(model, options);
        if (!ModelState.IsValid)
        {
            model.ExistingImagePath = question.ImagePath;
            return View(model);
        }

        if (model.Image is not null)
        {
            var oldPath = question.ImagePath;
            try { question.ImagePath = await images.SaveQuestionImageAsync(model.Image); }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("Image", ex.Message);
                model.ExistingImagePath = oldPath;
                return View(model);
            }
            images.DeleteQuestionImage(oldPath);
        }
        question.Text = model.Text.Trim();
        question.TimerSeconds = model.TimerSeconds;
        question.BasePoints = model.BasePoints;
        await UpdateQuestionOptionsAsync(question, options, model.CorrectOptionIndex);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(EditQuiz), new { id = quizId });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{quizId:int}/question/{questionId:int}/delete")]
    public async Task<IActionResult> DeleteQuestion(int quizId, int questionId)
    {
        var question = await db.Questions.SingleOrDefaultAsync(x => x.Id == questionId && x.QuizId == quizId);
        if (question is null) return NotFound();
        if (await db.SubmittedAnswers.AnyAsync(x => x.QuestionId == questionId) ||
            await db.LiveQuestionResults.AnyAsync(x => x.QuestionId == questionId))
        {
            TempData["Error"] = "This question has historical game results and cannot be deleted. Edit it or archive the quiz instead.";
            return RedirectToAction(nameof(EditQuiz), new { id = quizId });
        }
        images.DeleteQuestionImage(question.ImagePath);
        db.Questions.Remove(question);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(EditQuiz), new { id = quizId });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{id:int}/archive")]
    public async Task<IActionResult> ArchiveQuiz(int id)
    {
        var quiz = await db.Quizzes.FindAsync(id);
        if (quiz is null) return NotFound();
        quiz.IsArchived = true;
        await db.SaveChangesAsync();
        TempData["Success"] = $"\"{quiz.Title}\" was archived. Its questions and game history were preserved.";
        return RedirectToAction(nameof(Index));
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{id:int}/restore")]
    public async Task<IActionResult> RestoreQuiz(int id)
    {
        var quiz = await db.Quizzes.FindAsync(id);
        if (quiz is null) return NotFound();
        quiz.IsArchived = false;
        await db.SaveChangesAsync();
        TempData["Success"] = $"\"{quiz.Title}\" was restored and can be launched again.";
        return RedirectToAction(nameof(Index));
    }

    [ValidateAntiForgeryToken]
    [HttpPost("quiz/{id:int}/launch")]
    public async Task<IActionResult> Launch(int id)
    {
        try
        {
            var session = await games.CreateSessionAsync(id);
            return RedirectToAction(nameof(Live), new { pin = session.Pin });
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(EditQuiz), new { id });
        }
    }

    [HttpGet("live/{pin}")]
    public async Task<IActionResult> Live(string pin)
    {
        try
        {
            var snapshot = await games.GetSnapshotAsync(pin);
            var joinUrl = guestUrls.BuildJoinUrl(Request, pin);
            return View(new LiveHostViewModel { Pin = pin, QuizTitle = snapshot.QuizTitle, JoinUrl = joinUrl });
        }
        catch (InvalidOperationException) { return NotFound(); }
    }

    private Task<Quiz?> LoadQuizAsync(int id) =>
        db.Quizzes.Include(x => x.Questions.OrderBy(q => q.SortOrder)).ThenInclude(x => x.Options.OrderBy(o => o.SortOrder))
            .SingleOrDefaultAsync(x => x.Id == id);

    private static List<string> CleanOptions(IEnumerable<string>? options) =>
        (options ?? []).Select(x => x?.Trim() ?? "").Where(x => x.Length > 0).ToList();

    private void ValidateQuestion(QuestionFormViewModel model, IReadOnlyList<string> options)
    {
        if (options.Count is < 2 or > 4) ModelState.AddModelError("Options", "Provide 2 to 4 answer options.");
        if (model.CorrectOptionIndex < 0 || model.CorrectOptionIndex >= options.Count)
            ModelState.AddModelError("CorrectOptionIndex", "Select a correct answer from the completed options.");
    }

    private static Question CreateQuestion(QuestionFormViewModel model, IReadOnlyList<string> options, int sortOrder, string? imagePath) =>
        new()
        {
            Text = model.Text.Trim(), TimerSeconds = model.TimerSeconds, BasePoints = model.BasePoints,
            SortOrder = sortOrder, ImagePath = imagePath,
            Options = options.Select((text, index) => new AnswerOption { Text = text, SortOrder = index, IsCorrect = index == model.CorrectOptionIndex }).ToList()
        };

    private async Task UpdateQuestionOptionsAsync(Question question, IReadOnlyList<string> options, int correctOptionIndex)
    {
        var existingOptions = question.Options.OrderBy(x => x.SortOrder).ToList();
        for (var index = 0; index < options.Count; index++)
        {
            if (index < existingOptions.Count)
            {
                existingOptions[index].Text = options[index];
                existingOptions[index].SortOrder = index;
                existingOptions[index].IsCorrect = index == correctOptionIndex;
            }
            else
            {
                question.Options.Add(new AnswerOption
                {
                    Text = options[index],
                    SortOrder = index,
                    IsCorrect = index == correctOptionIndex
                });
            }
        }

        foreach (var removedOption in existingOptions.Skip(options.Count))
        {
            var hasSubmittedAnswers = await db.SubmittedAnswers.AnyAsync(x => x.AnswerOptionId == removedOption.Id);
            if (hasSubmittedAnswers)
            {
                removedOption.IsArchived = true;
                removedOption.IsCorrect = false;
            }
            else
            {
                db.AnswerOptions.Remove(removedOption);
            }
        }
    }
}
