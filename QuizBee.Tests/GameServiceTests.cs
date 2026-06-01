using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using QuizBee.Web.Data;
using QuizBee.Web.Models;
using QuizBee.Web.Services;
using QuizBee.Web.ViewModels;

namespace QuizBee.Tests;

public sealed class GameServiceTests
{
    [Fact]
    public void CalculatePoints_RewardsFastCorrectAnswers()
    {
        Assert.Equal(1000, GameService.CalculatePoints(1000, 20, 0));
        Assert.Equal(750, GameService.CalculatePoints(1000, 20, 10000));
        Assert.Equal(500, GameService.CalculatePoints(1000, 20, 20000));
    }

    [Fact]
    public async Task Join_RejectsCaseInsensitiveDuplicateNickname()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.JoinAsync(session.Pin, "Player One", "connection-1");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Game.JoinAsync(session.Pin, "player one", "connection-2"));

        Assert.Contains("already in use", error.Message);
    }

    [Fact]
    public async Task SubmitAnswer_AcceptsOnlyOneAnswerPerPlayerAndQuestion()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.JoinAsync(session.Pin, "Player One", "connection-1");
        var snapshot = await fixture.Game.StartAsync(session.Pin);
        var correctOption = snapshot.Question!.Options.Single(x => x.Text == "Correct");

        var receipt = await fixture.Game.SubmitAnswerAsync(session.Pin, "connection-1", correctOption.Id);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Game.SubmitAnswerAsync(session.Pin, "connection-1", correctOption.Id));

        Assert.True(receipt.IsCorrect);
        Assert.True(receipt.PointsAwarded > 0);
        Assert.Contains("Only one answer", error.Message);
    }

    [Fact]
    public async Task Start_ReturnsUtcQuestionTimestampForBrowserCountdown()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);

        var snapshot = await fixture.Game.StartAsync(session.Pin);

        Assert.Equal(DateTimeKind.Utc, snapshot.QuestionStartedAtUtc!.Value.Kind);
    }

    [Fact]
    public async Task Reconnect_RestoresParticipantAfterDisconnect()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        var joined = await fixture.Game.JoinAsync(session.Pin, "Player One", "connection-1");
        await fixture.Game.DisconnectAsync("connection-1");

        var reconnected = await fixture.Game.ReconnectAsync(session.Pin, joined.ReconnectToken, "connection-2");

        Assert.Equal(joined.ParticipantId, reconnected.ParticipantId);
        Assert.Equal(1, reconnected.Snapshot.ConnectedPlayerCount);
    }

    [Fact]
    public async Task LiveImageQuizScenario_ReachesFinalPodium()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.JoinAsync(session.Pin, "Fast Player", "connection-1");
        await fixture.Game.JoinAsync(session.Pin, "Second Player", "connection-2");

        var open = await fixture.Game.StartAsync(session.Pin);
        Assert.Equal(nameof(SessionState.QuestionOpen), open.State);
        Assert.Equal("/uploads/questions/sample.png", open.Question!.ImagePath);
        var correctOption = open.Question.Options.Single(x => x.Text == "Correct");
        await fixture.Game.SubmitAnswerAsync(session.Pin, "connection-1", correctOption.Id);

        var closed = await fixture.Game.CloseQuestionAsync(session.Pin);
        Assert.Equal(nameof(SessionState.QuestionClosed), closed.State);
        Assert.Equal(1, closed.Question!.Options.Single(x => x.Id == correctOption.Id).AnswerCount);

        var leaderboard = await fixture.Game.ShowLeaderboardAsync(session.Pin);
        Assert.Equal(nameof(SessionState.Leaderboard), leaderboard.State);
        Assert.Equal("Fast Player", leaderboard.Leaderboard[0].Nickname);

        var completed = await fixture.Game.NextQuestionAsync(session.Pin);
        Assert.Equal(nameof(SessionState.Completed), completed.State);
        Assert.Equal("Fast Player", completed.Leaderboard[0].Nickname);
    }

    [Fact]
    public async Task JoinDuringQuestion_CanOnlyScoreFromNextQuestion()
    {
        await using var fixture = await Fixture.CreateAsync(questionCount: 2);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        var open = await fixture.Game.StartAsync(session.Pin);
        var joined = await fixture.Game.JoinAsync(session.Pin, "Late Player", "connection-late");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Game.SubmitAnswerAsync(session.Pin, "connection-late", open.Question!.Options[0].Id));

        Assert.Equal(2, joined.EligibleFromQuestionNumber);
        Assert.Contains("next question", error.Message);
    }

    [Fact]
    public async Task QuizSettings_DefaultToManualRevealAndAfterEachQuestion()
    {
        await using var fixture = await Fixture.CreateAsync();
        var quiz = await fixture.Db.Quizzes.FindAsync(fixture.QuizId);

        Assert.Equal(QuestionWinnerAnnouncementMode.ManualReveal, quiz!.QuestionWinnerAnnouncementMode);
        Assert.Equal(LeaderboardAnnouncementMode.AfterEachQuestion, quiz.LeaderboardAnnouncementMode);
        Assert.True(quiz.PresentationScoreboardEnabled);
        Assert.False(quiz.AutomaticallyAdvanceAfterTimeout);
        Assert.Equal(5, quiz.AutoAdvanceDelaySeconds);
        Assert.Equal(5, quiz.AnswerDistributionDisplaySeconds);
        Assert.Equal(4, quiz.RoundWinnerDisplaySeconds);
        Assert.Equal(5, quiz.LeaderboardDisplaySeconds);
        Assert.Equal(ScoringMode.Standard, quiz.ScoringMode);
        Assert.True(quiz.AllowLateJoining);
        Assert.Equal(200, quiz.MaximumGuestCount);
        Assert.True(quiz.ShowCorrectAnswerFeedback);
        Assert.True(quiz.ShowAnswerDistributionChart);
        Assert.Equal(WinnerRevealAnimation.Celebration, quiz.WinnerRevealAnimation);
    }

    [Fact]
    public async Task AnswerChart_IsHiddenWhileOpenAndPublishesCountsAfterClose()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.JoinAsync(session.Pin, "Correct Player", "connection-correct");
        await fixture.Game.JoinAsync(session.Pin, "Wrong Player", "connection-wrong");
        var open = await fixture.Game.StartAsync(session.Pin);
        await fixture.Game.SubmitAnswerAsync(session.Pin, "connection-correct", open.Question!.Options.Single(x => x.Text == "Correct").Id);
        await fixture.Game.SubmitAnswerAsync(session.Pin, "connection-wrong", open.Question.Options.Single(x => x.Text == "Wrong").Id);

        Assert.Empty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).AnswerDistribution);
        await fixture.Game.CloseQuestionAsync(session.Pin);
        var display = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);

        Assert.True(display.IsAnswerChartVisible);
        Assert.Equal(2, display.AnswerDistribution.Count);
        Assert.All(display.AnswerDistribution, entry => Assert.Equal(50, entry.Percentage));
        Assert.Single(display.AnswerDistribution, entry => entry.IsCorrect);
    }

    [Fact]
    public async Task AnswerChart_HostCanHideAndShowPublicChart()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.StartWithPlayersAsync("Player");
        await fixture.Game.CloseQuestionAsync(session.Pin);

        await fixture.Game.SetAnswerChartVisibilityAsync(session.Pin, false);
        Assert.Empty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).AnswerDistribution);
        Assert.NotEmpty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Host)).AnswerDistribution);

        await fixture.Game.SetAnswerChartVisibilityAsync(session.Pin, true);
        Assert.Empty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Guest)).AnswerDistribution);
        Assert.NotEmpty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).AnswerDistribution);
    }

    [Fact]
    public async Task AnswerChart_DisabledNeverPublishesCountsAndCannotBeRevealed()
    {
        await using var fixture = await Fixture.CreateAsync(showAnswerDistributionChart: false);
        var session = await fixture.StartWithPlayersAsync("Player");
        await fixture.Game.CloseQuestionAsync(session.Pin);

        Assert.Empty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).AnswerDistribution);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Game.SetAnswerChartVisibilityAsync(session.Pin, true));
        Assert.Contains("disabled", error.Message);
    }

    [Fact]
    public async Task Join_EnforcesCapacityAndLateJoinConfiguration()
    {
        await using var capacityFixture = await Fixture.CreateAsync(maximumGuestCount: 1);
        var capacitySession = await capacityFixture.Game.CreateSessionAsync(capacityFixture.QuizId);
        await capacityFixture.Game.JoinAsync(capacitySession.Pin, "First", "connection-first");
        var capacityError = await Assert.ThrowsAsync<InvalidOperationException>(
            () => capacityFixture.Game.JoinAsync(capacitySession.Pin, "Second", "connection-second"));
        Assert.Contains("capacity", capacityError.Message);

        await using var lateJoinFixture = await Fixture.CreateAsync(allowLateJoining: false);
        var lateJoinSession = await lateJoinFixture.Game.CreateSessionAsync(lateJoinFixture.QuizId);
        await lateJoinFixture.Game.StartAsync(lateJoinSession.Pin);
        var lateJoinError = await Assert.ThrowsAsync<InvalidOperationException>(
            () => lateJoinFixture.Game.JoinAsync(lateJoinSession.Pin, "Late", "connection-late"));
        Assert.Contains("already started", lateJoinError.Message);
    }

    [Fact]
    public async Task Join_AllowsDuplicateNicknameWhenConfigured()
    {
        await using var fixture = await Fixture.CreateAsync(allowDuplicateNicknames: true);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);

        await fixture.Game.JoinAsync(session.Pin, "Player", "connection-1");
        await fixture.Game.JoinAsync(session.Pin, "Player", "connection-2");

        Assert.Equal(2, await fixture.Db.Participants.CountAsync());
    }

    [Theory]
    [InlineData(ScoringMode.Standard, 1000)]
    [InlineData(ScoringMode.NoPoints, 0)]
    public async Task SubmitAnswer_UsesConfiguredScoringMode(ScoringMode scoringMode, int expectedPoints)
    {
        await using var fixture = await Fixture.CreateAsync(scoringMode: scoringMode);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.JoinAsync(session.Pin, "Player", "connection-player");
        var snapshot = await fixture.Game.StartAsync(session.Pin);

        var receipt = await fixture.Game.SubmitAnswerAsync(session.Pin, "connection-player", snapshot.Question!.Options.Single(x => x.Text == "Correct").Id);

        Assert.Equal(expectedPoints, receipt.PointsAwarded);
    }

    [Fact]
    public async Task SpeedBasedLeaderboard_RanksCorrectGuestsByCumulativeResponseTime()
    {
        await using var fixture = await Fixture.CreateAsync(scoringMode: ScoringMode.SpeedBased);
        var session = await fixture.StartWithPlayersAsync("Slower", "Faster");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Slower", 900);
        await fixture.AddCorrectAnswerAsync(session.Pin, "Faster", 150);

        var snapshot = await fixture.Game.CloseQuestionAsync(session.Pin);

        Assert.Equal("Faster", snapshot.Leaderboard[0].Nickname);
        Assert.Equal("1 correct - 0.15 sec", snapshot.Leaderboard[0].DisplayMetric);
    }

    [Fact]
    public async Task Session_KeepsGameplaySnapshotAfterQuizSettingsChange()
    {
        await using var fixture = await Fixture.CreateAsync(allowLateJoining: false, maximumGuestCount: 3);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        var quiz = await fixture.Db.Quizzes.FindAsync(fixture.QuizId);
        quiz!.AllowLateJoining = true;
        quiz.MaximumGuestCount = 99;
        await fixture.Db.SaveChangesAsync();

        var storedSession = await fixture.Db.LiveSessions.FindAsync(session.Id);

        Assert.False(storedSession!.AllowLateJoining);
        Assert.Equal(3, storedSession.MaximumGuestCount);
    }

    [Fact]
    public async Task GuestSnapshot_ProjectorOnlyModeHidesQuestionCopyAndAnswerFeedback()
    {
        await using var fixture = await Fixture.CreateAsync(
            guestQuestionDisplayMode: GuestQuestionDisplayMode.ProjectorOnly,
            showCorrectAnswerFeedback: false);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.JoinAsync(session.Pin, "Player", "connection-player");
        var host = await fixture.Game.StartAsync(session.Pin);
        await fixture.Game.SubmitAnswerAsync(session.Pin, "connection-player", host.Question!.Options.Single(x => x.Text == "Correct").Id);
        await fixture.Game.CloseQuestionAsync(session.Pin);

        var guest = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Guest);

        Assert.Equal("Choose your answer", guest.Question!.Text);
        Assert.Null(guest.Question.ImagePath);
        Assert.All(guest.Question.Options, option =>
        {
            Assert.Equal("", option.Text);
            Assert.Null(option.IsCorrect);
        });
    }

    [Fact]
    public async Task TimerExpiry_ClosesQuestionWithoutAdvancingWhenSettingIsDisabled()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.StartAsync(session.Pin);
        await fixture.MakeCurrentQuestionDueAsync(session.Id);

        var changed = await fixture.Game.ProcessDueAutoAdvanceAsync();
        var snapshot = await fixture.Game.GetSnapshotAsync(session.Pin);

        Assert.Equal([session.Pin], changed);
        Assert.Equal(nameof(SessionState.QuestionClosed), snapshot.State);
        Assert.Null(snapshot.AutoAdvanceAtUtc);
    }

    [Fact]
    public async Task AutoAdvance_OpensNextQuestionOnceAfterScheduledDelay()
    {
        await using var fixture = await Fixture.CreateAsync(
            questionCount: 2,
            winnerMode: QuestionWinnerAnnouncementMode.AutomaticReveal,
            automaticallyAdvance: true);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.StartAsync(session.Pin);
        await fixture.MakeCurrentQuestionDueAsync(session.Id);

        await fixture.Game.ProcessDueAutoAdvanceAsync();
        var reviewing = await fixture.Game.GetSnapshotAsync(session.Pin);
        Assert.Equal(nameof(SessionState.QuestionClosed), reviewing.State);
        Assert.Equal(nameof(ProjectorPhase.AnswerDistribution), reviewing.ProjectorPhase);
        Assert.NotNull(reviewing.AutoAdvanceAtUtc);
        Assert.Equal(DateTimeKind.Utc, reviewing.AutoAdvanceAtUtc!.Value.Kind);

        await fixture.AdvanceScheduledPresentationAsync(session.Id);
        await fixture.AdvanceScheduledPresentationAsync(session.Id);
        await fixture.AdvanceScheduledPresentationAsync(session.Id);
        var advanced = await fixture.Game.GetSnapshotAsync(session.Pin);

        Assert.Equal(nameof(SessionState.QuestionOpen), advanced.State);
        Assert.Equal(2, advanced.CurrentQuestionNumber);
    }

    [Fact]
    public async Task ManualWinnerDecision_PausesThenSchedulesAutoAdvance()
    {
        await using var fixture = await Fixture.CreateAsync(questionCount: 2, automaticallyAdvance: true);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.StartAsync(session.Pin);
        await fixture.MakeCurrentQuestionDueAsync(session.Id);

        await fixture.Game.ProcessDueAutoAdvanceAsync();
        var paused = await fixture.Game.GetSnapshotAsync(session.Pin);
        Assert.True(paused.IsAutoAdvancePaused);
        Assert.Null(paused.AutoAdvanceAtUtc);

        var scheduled = await fixture.Game.SkipQuestionWinnerRevealAsync(session.Pin);
        Assert.False(scheduled.IsAutoAdvancePaused);
        Assert.NotNull(scheduled.AutoAdvanceAtUtc);
    }

    [Fact]
    public async Task HostCanPauseResumeAndImmediatelyOverrideAutoAdvance()
    {
        await using var fixture = await Fixture.CreateAsync(
            questionCount: 2,
            winnerMode: QuestionWinnerAnnouncementMode.AutomaticReveal,
            automaticallyAdvance: true);
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.StartAsync(session.Pin);
        await fixture.MakeCurrentQuestionDueAsync(session.Id);
        await fixture.Game.ProcessDueAutoAdvanceAsync();

        var paused = await fixture.Game.SetAutoAdvancePausedAsync(session.Pin, true);
        Assert.True(paused.IsAutoAdvancePaused);
        Assert.Null(paused.AutoAdvanceAtUtc);
        var resumed = await fixture.Game.SetAutoAdvancePausedAsync(session.Pin, false);
        Assert.False(resumed.IsAutoAdvancePaused);
        Assert.NotNull(resumed.AutoAdvanceAtUtc);

        var advanced = await fixture.Game.NextQuestionAsync(session.Pin);
        Assert.Equal(nameof(SessionState.QuestionOpen), advanced.State);
        Assert.Equal(2, advanced.CurrentQuestionNumber);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void AutoAdvanceDelay_ValidatesAllowedRange(int seconds, bool expectedValid)
    {
        var model = new QuizFormViewModel { Title = "Quiz", AutoAdvanceDelaySeconds = seconds };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(model, new ValidationContext(model), results, true);

        Assert.Equal(expectedValid, valid);
    }

    [Fact]
    public async Task AutoAdvance_LastQuestionCompletesWithFinalPodium()
    {
        await using var fixture = await Fixture.CreateAsync(
            winnerMode: QuestionWinnerAnnouncementMode.AutomaticReveal,
            automaticallyAdvance: true);
        var session = await fixture.StartWithPlayersAsync("Winner");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Winner", 100);
        await fixture.MakeCurrentQuestionDueAsync(session.Id);
        await fixture.Game.ProcessDueAutoAdvanceAsync();
        await fixture.AdvanceScheduledPresentationAsync(session.Id);
        await fixture.AdvanceScheduledPresentationAsync(session.Id);
        await fixture.AdvanceScheduledPresentationAsync(session.Id);
        var completed = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);

        Assert.Equal(nameof(SessionState.Completed), completed.State);
        Assert.Equal("Winner", completed.Leaderboard[0].Nickname);
    }

    [Fact]
    public async Task ManualReveal_OnlyPublishesRequestedFastestGuest()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.StartWithPlayersAsync("Fast", "Second", "Third");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Fast", 100);
        await fixture.AddCorrectAnswerAsync(session.Pin, "Second", 200);
        await fixture.AddCorrectAnswerAsync(session.Pin, "Third", 300);

        await fixture.Game.CloseQuestionAsync(session.Pin);
        var hidden = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Guest);
        var revealed = await fixture.Game.RevealFastestGuestAsync(session.Pin);
        var published = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);

        Assert.Null(hidden.QuestionWinner);
        Assert.Equal(nameof(QuestionWinnerRevealStatus.RevealedFastestOnly), revealed.QuestionWinner!.RevealStatus);
        Assert.Equal(["Fast"], published.QuestionWinner!.Placements.Select(x => x.Nickname));
    }

    [Fact]
    public async Task ManualTopThreeReveal_UsesResponseTimeThenTimestampThenAnswerId()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.StartWithPlayersAsync("Later", "Earlier", "LowestId", "Fourth");
        var started = (await fixture.Db.LiveSessions.FindAsync(session.Id))!.CurrentQuestionStartedAtUtc!.Value;
        await fixture.AddCorrectAnswerAsync(session.Pin, "LowestId", 200, started.AddMilliseconds(500));
        await fixture.AddCorrectAnswerAsync(session.Pin, "Earlier", 200, started.AddMilliseconds(400));
        await fixture.AddCorrectAnswerAsync(session.Pin, "Later", 200, started.AddMilliseconds(500));
        await fixture.AddCorrectAnswerAsync(session.Pin, "Fourth", 300, started.AddMilliseconds(300));

        await fixture.Game.CloseQuestionAsync(session.Pin);
        await fixture.Game.RevealTopThreeFastestAsync(session.Pin);
        var published = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Guest);

        Assert.Equal(["Earlier", "LowestId", "Later"], published.QuestionWinner!.Placements.Select(x => x.Nickname));
    }

    [Fact]
    public async Task AutomaticReveal_PublishesAvailableTopThree()
    {
        await using var fixture = await Fixture.CreateAsync(winnerMode: QuestionWinnerAnnouncementMode.AutomaticReveal);
        var session = await fixture.StartWithPlayersAsync("First", "Second");
        await fixture.AddCorrectAnswerAsync(session.Pin, "First", 100);
        await fixture.AddCorrectAnswerAsync(session.Pin, "Second", 200);

        await fixture.Game.CloseQuestionAsync(session.Pin);
        var graph = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);
        await fixture.Game.AdvancePresentationAsync(session.Pin);
        var published = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);

        Assert.Equal(nameof(ProjectorPhase.AnswerDistribution), graph.ProjectorPhase);
        Assert.Null(graph.QuestionWinner);
        Assert.Equal(nameof(ProjectorPhase.Winner), published.ProjectorPhase);
        Assert.Equal(nameof(QuestionWinnerRevealStatus.RevealedTopThree), published.QuestionWinner!.RevealStatus);
        Assert.Equal(["First", "Second"], published.QuestionWinner.Placements.Select(x => x.Nickname));
    }

    [Fact]
    public async Task HiddenMode_PersistsAuditResultWithoutPublishingNames()
    {
        await using var fixture = await Fixture.CreateAsync(winnerMode: QuestionWinnerAnnouncementMode.Hidden);
        var session = await fixture.StartWithPlayersAsync("Fast");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Fast", 100);

        var host = await fixture.Game.CloseQuestionAsync(session.Pin);
        var published = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Guest);

        Assert.Equal(nameof(QuestionWinnerRevealStatus.Hidden), host.QuestionWinner!.RevealStatus);
        Assert.Equal("Fast", host.QuestionWinner.Placements[0].Nickname);
        Assert.Null(published.QuestionWinner);
    }

    [Fact]
    public async Task RevealTopThree_WithNoCorrectAnswerPublishesEmptyResult()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.StartWithPlayersAsync("Player");

        await fixture.Game.CloseQuestionAsync(session.Pin);
        await fixture.Game.RevealTopThreeFastestAsync(session.Pin);
        var published = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);

        Assert.Equal(0, published.QuestionWinner!.CorrectAnswerCount);
        Assert.Empty(published.QuestionWinner.Placements);
    }

    [Fact]
    public async Task SkipAnnouncement_IsPermanent()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.StartWithPlayersAsync("Fast");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Fast", 100);
        await fixture.Game.CloseQuestionAsync(session.Pin);

        await fixture.Game.SkipQuestionWinnerRevealAsync(session.Pin);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Game.RevealTopThreeFastestAsync(session.Pin));

        Assert.Contains("already been handled", error.Message);
        Assert.Null((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Guest)).QuestionWinner);
    }

    [Fact]
    public async Task FastestResult_ExcludesGuestWhoJoinedDuringQuestion()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        await fixture.Game.StartAsync(session.Pin);
        await fixture.Game.JoinAsync(session.Pin, "Late Player", "connection-late");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Late Player", 100);

        await fixture.Game.CloseQuestionAsync(session.Pin);
        await fixture.Game.RevealTopThreeFastestAsync(session.Pin);
        var published = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);

        Assert.Equal(0, published.QuestionWinner!.CorrectAnswerCount);
        Assert.Empty(published.QuestionWinner.Placements);
    }

    [Fact]
    public async Task DisplayScoreboard_RequiresHostVisibilityAndAfterEachQuestionMode()
    {
        await using var fixture = await Fixture.CreateAsync();
        var session = await fixture.StartWithPlayersAsync("Player");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Player", 100);
        await fixture.Game.CloseQuestionAsync(session.Pin);
        Assert.Empty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).Leaderboard);

        await fixture.Game.ShowLeaderboardAsync(session.Pin);
        Assert.NotEmpty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).Leaderboard);

        await fixture.Game.SetScoreboardVisibilityAsync(session.Pin, false);
        Assert.Empty((await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display)).Leaderboard);
    }

    [Fact]
    public async Task EndOfQuizOnly_LocksEarlyScoreboardAndPublishesFinalPodium()
    {
        await using var fixture = await Fixture.CreateAsync(leaderboardMode: LeaderboardAnnouncementMode.EndOfQuizOnly);
        var session = await fixture.StartWithPlayersAsync("Player");
        await fixture.AddCorrectAnswerAsync(session.Pin, "Player", 100);
        await fixture.Game.CloseQuestionAsync(session.Pin);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Game.ShowLeaderboardAsync(session.Pin));
        Assert.Contains("locked", error.Message);

        await fixture.Game.NextQuestionAsync(session.Pin);
        var finalDisplay = await fixture.Game.GetSnapshotAsync(session.Pin, SnapshotAudience.Display);
        Assert.Equal(nameof(SessionState.Completed), finalDisplay.State);
        Assert.Equal("Player", finalDisplay.Leaderboard[0].Nickname);
    }

    [Fact]
    public async Task ArchivedQuiz_CannotLaunchUntilRestored()
    {
        await using var fixture = await Fixture.CreateAsync();
        var quiz = await fixture.Db.Quizzes.FindAsync(fixture.QuizId);
        quiz!.IsArchived = true;
        await fixture.Db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Game.CreateSessionAsync(fixture.QuizId));
        Assert.Contains("not found", error.Message);

        quiz.IsArchived = false;
        await fixture.Db.SaveChangesAsync();
        var session = await fixture.Game.CreateSessionAsync(fixture.QuizId);
        Assert.Equal(fixture.QuizId, session.QuizId);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public required AppDbContext Db { get; init; }
        public required GameService Game { get; init; }
        public int QuizId { get; init; }

        public static async Task<Fixture> CreateAsync(
            int questionCount = 1,
            QuestionWinnerAnnouncementMode winnerMode = QuestionWinnerAnnouncementMode.ManualReveal,
            LeaderboardAnnouncementMode leaderboardMode = LeaderboardAnnouncementMode.AfterEachQuestion,
            bool automaticallyAdvance = false,
            bool allowDuplicateNicknames = false,
            bool allowLateJoining = true,
            int maximumGuestCount = 200,
            ScoringMode scoringMode = ScoringMode.Standard,
            GuestQuestionDisplayMode guestQuestionDisplayMode = GuestQuestionDisplayMode.BothDevices,
            bool showCorrectAnswerFeedback = true,
            bool showAnswerDistributionChart = true,
            WinnerRevealAnimation winnerRevealAnimation = WinnerRevealAnimation.Celebration)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var db = new AppDbContext(options);
            var quiz = new Quiz
            {
                Title = "Image Quiz",
                QuestionWinnerAnnouncementMode = winnerMode,
                LeaderboardAnnouncementMode = leaderboardMode,
                AutomaticallyAdvanceAfterTimeout = automaticallyAdvance,
                AllowDuplicateNicknames = allowDuplicateNicknames,
                AllowLateJoining = allowLateJoining,
                MaximumGuestCount = maximumGuestCount,
                ScoringMode = scoringMode,
                GuestQuestionDisplayMode = guestQuestionDisplayMode,
                ShowCorrectAnswerFeedback = showCorrectAnswerFeedback,
                ShowAnswerDistributionChart = showAnswerDistributionChart,
                WinnerRevealAnimation = winnerRevealAnimation,
                Questions = Enumerable.Range(0, questionCount).Select(index =>
                    new Question
                    {
                        Text = $"Guess the image {index + 1}",
                        SortOrder = index,
                        TimerSeconds = 20,
                        BasePoints = 1000,
                        ImagePath = "/uploads/questions/sample.png",
                        Options =
                        [
                            new AnswerOption { Text = "Correct", SortOrder = 0, IsCorrect = true },
                            new AnswerOption { Text = "Wrong", SortOrder = 1 }
                        ]
                    }).ToList()
            };
            db.Quizzes.Add(quiz);
            await db.SaveChangesAsync();
            return new Fixture { Db = db, QuizId = quiz.Id, Game = new GameService(db, TimeProvider.System) };
        }

        public async Task<LiveSession> StartWithPlayersAsync(params string[] nicknames)
        {
            var session = await Game.CreateSessionAsync(QuizId);
            foreach (var nickname in nicknames)
            {
                await Game.JoinAsync(session.Pin, nickname, $"connection-{nickname}");
            }
            await Game.StartAsync(session.Pin);
            return session;
        }

        public async Task AddCorrectAnswerAsync(string pin, string nickname, int responseMilliseconds, DateTime? answeredAtUtc = null)
        {
            var session = await Db.LiveSessions.SingleAsync(x => x.Pin == pin);
            var participant = await Db.Participants.SingleAsync(x => x.LiveSessionId == session.Id && x.Nickname == nickname);
            var question = await Db.Questions.Include(x => x.Options).OrderBy(x => x.SortOrder).FirstAsync(x => x.QuizId == QuizId);
            var correctOption = question.Options.Single(x => x.IsCorrect);
            Db.SubmittedAnswers.Add(new SubmittedAnswer
            {
                ParticipantId = participant.Id,
                QuestionId = question.Id,
                AnswerOptionId = correctOption.Id,
                IsCorrect = true,
                PointsAwarded = 1000,
                ResponseMilliseconds = responseMilliseconds,
                AnsweredAtUtc = answeredAtUtc ?? session.CurrentQuestionStartedAtUtc!.Value.AddMilliseconds(responseMilliseconds)
            });
            participant.Score += 1000;
            await Db.SaveChangesAsync();
        }

        public async Task MakeCurrentQuestionDueAsync(int sessionId)
        {
            var session = await Db.LiveSessions.FindAsync(sessionId);
            session!.CurrentQuestionStartedAtUtc = DateTime.UtcNow.AddMinutes(-5);
            await Db.SaveChangesAsync();
        }

        public async Task MakeAutoAdvanceDueAsync(int sessionId)
        {
            var session = await Db.LiveSessions.FindAsync(sessionId);
            session!.AutoAdvanceAtUtc = DateTime.UtcNow.AddSeconds(-1);
            await Db.SaveChangesAsync();
        }

        public async Task AdvanceScheduledPresentationAsync(int sessionId)
        {
            await MakeAutoAdvanceDueAsync(sessionId);
            await Game.ProcessDueAutoAdvanceAsync();
        }

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }
}
