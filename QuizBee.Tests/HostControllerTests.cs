using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using QuizBee.Web.Controllers;
using QuizBee.Web.Data;
using QuizBee.Web.Models;
using QuizBee.Web.ViewModels;

namespace QuizBee.Tests;

public sealed class HostControllerTests
{
    [Fact]
    public async Task EditQuestion_PreservesReferencedOptionsAndArchivesRemovedChoice()
    {
        await using var fixture = await Fixture.CreateAsync();
        var originalOptionIds = await fixture.Db.AnswerOptions.OrderBy(x => x.SortOrder).Select(x => x.Id).ToListAsync();

        var result = await fixture.Controller.EditQuestion(fixture.QuizId, fixture.QuestionId, new QuestionFormViewModel
        {
            Text = "Updated question",
            TimerSeconds = 30,
            BasePoints = 1200,
            CorrectOptionIndex = 0,
            Options = ["Renamed correct", "Renamed wrong", "", ""]
        });

        Assert.IsType<RedirectToActionResult>(result);
        var activeOptions = await fixture.Db.AnswerOptions.OrderBy(x => x.SortOrder).ToListAsync();
        var allOptions = await fixture.Db.AnswerOptions.IgnoreQueryFilters().OrderBy(x => x.SortOrder).ToListAsync();
        Assert.Equal(originalOptionIds.Take(2), activeOptions.Select(x => x.Id));
        Assert.Equal(["Renamed correct", "Renamed wrong"], activeOptions.Select(x => x.Text));
        Assert.True(allOptions.Single(x => x.Id == originalOptionIds[2]).IsArchived);
        Assert.Equal(originalOptionIds[2], (await fixture.Db.SubmittedAnswers.SingleAsync()).AnswerOptionId);
    }

    [Fact]
    public async Task DeleteQuestion_WithHistoricalAnswerIsRejected()
    {
        await using var fixture = await Fixture.CreateAsync();

        var result = await fixture.Controller.DeleteQuestion(fixture.QuizId, fixture.QuestionId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(await fixture.Db.Questions.FindAsync(fixture.QuestionId));
        Assert.Contains("historical game results", fixture.Controller.TempData["Error"]?.ToString());
    }

    [Fact]
    public async Task ArchiveAndRestoreQuiz_PreservesQuestionsSessionsAndAnswers()
    {
        await using var fixture = await Fixture.CreateAsync();
        var before = await fixture.GetHistoryCountsAsync();

        var archived = await fixture.Controller.ArchiveQuiz(fixture.QuizId);
        Assert.IsType<RedirectToActionResult>(archived);
        Assert.True((await fixture.Db.Quizzes.FindAsync(fixture.QuizId))!.IsArchived);

        var restored = await fixture.Controller.RestoreQuiz(fixture.QuizId);
        Assert.IsType<RedirectToActionResult>(restored);
        Assert.False((await fixture.Db.Quizzes.FindAsync(fixture.QuizId))!.IsArchived);
        Assert.Equal(before, await fixture.GetHistoryCountsAsync());
        Assert.Contains("restored", fixture.Controller.TempData["Success"]?.ToString());
    }

    [Fact]
    public void HostController_RestrictsActionsToAdminAndHostRoles()
    {
        var authorize = Assert.Single(typeof(HostController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal("Admin,Host", authorize.Roles);
    }

    [Theory]
    [InlineData(typeof(PlayController))]
    [InlineData(typeof(DisplayController))]
    [InlineData(typeof(QrController))]
    public void GuestFacingControllers_ExplicitlyAllowAnonymousAccess(Type controllerType)
    {
        Assert.Single(controllerType.GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public required AppDbContext Db { get; init; }
        public required HostController Controller { get; init; }
        public int QuizId { get; init; }
        public int QuestionId { get; init; }

        public async Task<(int Questions, int Sessions, int Answers)> GetHistoryCountsAsync() =>
            (await Db.Questions.CountAsync(x => x.QuizId == QuizId),
             await Db.LiveSessions.CountAsync(x => x.QuizId == QuizId),
             await Db.SubmittedAnswers.CountAsync(x => x.QuestionId == QuestionId));

        public static async Task<Fixture> CreateAsync()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var db = new AppDbContext(options);
            var quiz = new Quiz
            {
                Title = "Historical quiz",
                Questions =
                [
                    new Question
                    {
                        Text = "Original question",
                        Options =
                        [
                            new AnswerOption { Text = "Correct", SortOrder = 0, IsCorrect = true },
                            new AnswerOption { Text = "Wrong", SortOrder = 1 },
                            new AnswerOption { Text = "Historical wrong", SortOrder = 2 }
                        ]
                    }
                ]
            };
            db.Quizzes.Add(quiz);
            await db.SaveChangesAsync();

            var session = new LiveSession { QuizId = quiz.Id, Pin = "123456" };
            var participant = new Participant
            {
                LiveSession = session,
                Nickname = "Player",
                ReconnectTokenHash = "token"
            };
            db.SubmittedAnswers.Add(new SubmittedAnswer
            {
                Participant = participant,
                QuestionId = quiz.Questions[0].Id,
                AnswerOptionId = quiz.Questions[0].Options[2].Id
            });
            await db.SaveChangesAsync();

            var controller = new HostController(db, null!, null!, null!)
            {
                TempData = new TempDataDictionary(new DefaultHttpContext(), new TestTempDataProvider())
            };
            return new Fixture { Db = db, Controller = controller, QuizId = quiz.Id, QuestionId = quiz.Questions[0].Id };
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
