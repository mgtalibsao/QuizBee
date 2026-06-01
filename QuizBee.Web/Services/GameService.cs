using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.EntityFrameworkCore;
using QuizBee.Web.Data;
using QuizBee.Web.Models;

namespace QuizBee.Web.Services;

public sealed class GameService(AppDbContext db, TimeProvider clock) : IGameService
{
    public async Task<LiveSession> CreateSessionAsync(int quizId, CancellationToken cancellationToken = default)
    {
        var quiz = await db.Quizzes.Include(x => x.Questions).ThenInclude(x => x.Options)
            .SingleOrDefaultAsync(x => x.Id == quizId && !x.IsArchived, cancellationToken)
            ?? throw new InvalidOperationException("Quiz not found.");

        ValidateQuiz(quiz);
        var pin = await CreateUniquePinAsync(cancellationToken);
        var questionIds = quiz.Questions.OrderBy(x => x.SortOrder).Select(x => x.Id).ToList();
        if (quiz.ShuffleQuestionOrder) Random.Shared.Shuffle(CollectionsMarshal.AsSpan(questionIds));
        var session = new LiveSession
        {
            QuizId = quizId,
            Pin = pin,
            QuestionWinnerAnnouncementMode = quiz.QuestionWinnerAnnouncementMode,
            LeaderboardAnnouncementMode = quiz.LeaderboardAnnouncementMode,
            PresentationScoreboardEnabled = quiz.PresentationScoreboardEnabled,
            AutomaticallyAdvanceAfterTimeout = quiz.AutomaticallyAdvanceAfterTimeout,
            AutoAdvanceDelaySeconds = quiz.AutoAdvanceDelaySeconds,
            AnswerDistributionDisplaySeconds = quiz.AnswerDistributionDisplaySeconds,
            RoundWinnerDisplaySeconds = quiz.RoundWinnerDisplaySeconds,
            LeaderboardDisplaySeconds = quiz.LeaderboardDisplaySeconds,
            ScoringMode = quiz.ScoringMode,
            AllowDuplicateNicknames = quiz.AllowDuplicateNicknames,
            AllowLateJoining = quiz.AllowLateJoining,
            MaximumGuestCount = quiz.MaximumGuestCount,
            ShowParticipantListOnDisplay = quiz.ShowParticipantListOnDisplay,
            ShowCorrectAnswerFeedback = quiz.ShowCorrectAnswerFeedback,
            GuestQuestionDisplayMode = quiz.GuestQuestionDisplayMode,
            ShuffleAnswerOptions = quiz.ShuffleAnswerOptions,
            ShowAnswerDistributionChart = quiz.ShowAnswerDistributionChart,
            WinnerRevealAnimation = quiz.WinnerRevealAnimation,
            QuestionOrderCsv = string.Join(',', questionIds)
        };
        db.LiveSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<GameSnapshotDto> GetSnapshotAsync(
        string pin,
        SnapshotAudience audience = SnapshotAudience.Host,
        CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        return await CreateSnapshotAsync(session, audience, cancellationToken);
    }

    public async Task<JoinResultDto> JoinAsync(string pin, string nickname, string connectionId, CancellationToken cancellationToken = default)
    {
        nickname = NormalizeNickname(nickname);
        var session = await db.LiveSessions.SingleOrDefaultAsync(x => x.Pin == pin, cancellationToken)
            ?? throw new InvalidOperationException("Game PIN was not found.");
        if (session.State == SessionState.Completed) throw new InvalidOperationException("This game has ended.");
        if (session.IsJoinLocked) throw new InvalidOperationException("The host has locked this game.");
        if (!session.AllowLateJoining && session.State != SessionState.Lobby)
            throw new InvalidOperationException("Joining is closed because this quiz has already started.");
        if (await db.Participants.CountAsync(x => x.LiveSessionId == session.Id, cancellationToken) >= session.MaximumGuestCount)
            throw new InvalidOperationException("This quiz has reached its guest capacity.");
        var normalizedNickname = nickname.ToUpper();
        if (!session.AllowDuplicateNicknames &&
            await db.Participants.AnyAsync(x => x.LiveSessionId == session.Id && x.Nickname.ToUpper() == normalizedNickname, cancellationToken))
            throw new InvalidOperationException("That nickname is already in use for this game.");

        var token = CreateToken();
        var participant = new Participant
        {
            LiveSessionId = session.Id,
            Nickname = nickname,
            ConnectionId = connectionId,
            ReconnectTokenHash = HashToken(token),
            EligibleFromQuestionIndex = session.State == SessionState.Lobby ? 0 : session.CurrentQuestionIndex + 1
        };
        db.Participants.Add(participant);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("That nickname is already in use for this game.");
        }

        var snapshot = await GetSnapshotAsync(pin, SnapshotAudience.Guest, cancellationToken);
        return new JoinResultDto(participant.Id, participant.Nickname, token, snapshot.PlayerCount, participant.EligibleFromQuestionIndex + 1, snapshot);
    }

    public async Task<JoinResultDto> ReconnectAsync(string pin, string reconnectToken, string connectionId, CancellationToken cancellationToken = default)
    {
        var tokenHash = HashToken(reconnectToken);
        var participant = await db.Participants.Include(x => x.LiveSession)
            .SingleOrDefaultAsync(x => x.LiveSession!.Pin == pin && x.ReconnectTokenHash == tokenHash, cancellationToken)
            ?? throw new InvalidOperationException("Reconnect token is invalid. Join again with a new nickname.");
        if (participant.LiveSession!.State == SessionState.Completed) throw new InvalidOperationException("This game has ended.");

        participant.ConnectionId = connectionId;
        participant.IsConnected = true;
        await db.SaveChangesAsync(cancellationToken);
        var snapshot = await GetSnapshotAsync(pin, SnapshotAudience.Guest, cancellationToken);
        return new JoinResultDto(participant.Id, participant.Nickname, reconnectToken, snapshot.PlayerCount, participant.EligibleFromQuestionIndex + 1, snapshot);
    }

    public async Task<DisconnectResult?> DisconnectAsync(string connectionId, CancellationToken cancellationToken = default)
    {
        var participant = await db.Participants.Include(x => x.LiveSession)
            .SingleOrDefaultAsync(x => x.ConnectionId == connectionId, cancellationToken);
        if (participant is null) return null;
        participant.IsConnected = false;
        participant.ConnectionId = null;
        await db.SaveChangesAsync(cancellationToken);
        var connected = await db.Participants.CountAsync(x => x.LiveSessionId == participant.LiveSessionId && x.IsConnected, cancellationToken);
        return new DisconnectResult(participant.LiveSession!.Pin, connected);
    }

    public async Task<GameSnapshotDto> StartAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State != SessionState.Lobby) throw new InvalidOperationException("The game has already started.");
        session.CurrentQuestionIndex = 0;
        OpenCurrentQuestion(session);
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> CloseQuestionAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State != SessionState.QuestionOpen) throw new InvalidOperationException("There is no open question.");
        await CloseCurrentQuestionAsync(session, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> ShowLeaderboardAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State is not (SessionState.QuestionClosed or SessionState.Leaderboard))
            throw new InvalidOperationException("Close the current question before showing the scoreboard.");
        EnsureLeaderboardCanBeShown(session);
        session.State = SessionState.Leaderboard;
        session.IsScoreboardVisible = session.PresentationScoreboardEnabled;
        session.ProjectorPhase = ProjectorPhase.Leaderboard;
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> NextQuestionAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State is not (SessionState.QuestionClosed or SessionState.Leaderboard))
            throw new InvalidOperationException("Close the current question before advancing.");

        await AdvanceToNextQuestionAsync(session, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> AdvancePresentationAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State is not (SessionState.QuestionClosed or SessionState.Leaderboard))
            throw new InvalidOperationException("Close the current question before continuing the display.");
        var result = await GetCurrentQuestionResultAsync(session, cancellationToken);
        if (result?.RevealStatus == QuestionWinnerRevealStatus.Pending)
            throw new InvalidOperationException("Reveal or skip the fastest-answer announcement before continuing the display.");
        await AdvanceProjectorPhaseAsync(session, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> SetJoinLockAsync(string pin, bool isLocked, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State == SessionState.Completed) throw new InvalidOperationException("This game has ended.");
        session.IsJoinLocked = isLocked;
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public Task<GameSnapshotDto> RevealFastestGuestAsync(string pin, CancellationToken cancellationToken = default) =>
        RevealQuestionWinnerAsync(pin, QuestionWinnerRevealStatus.RevealedFastestOnly, cancellationToken);

    public Task<GameSnapshotDto> RevealTopThreeFastestAsync(string pin, CancellationToken cancellationToken = default) =>
        RevealQuestionWinnerAsync(pin, QuestionWinnerRevealStatus.RevealedTopThree, cancellationToken);

    public async Task<GameSnapshotDto> SkipQuestionWinnerRevealAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        var result = await RequirePendingManualResultAsync(session, cancellationToken);
        result.RevealStatus = QuestionWinnerRevealStatus.Skipped;
        if (!session.AutomaticallyAdvanceAfterTimeout) session.ProjectorPhase = ProjectorPhase.Leaderboard;
        ScheduleAfterWinnerDecision(session);
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> SetScoreboardVisibilityAsync(string pin, bool isVisible, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (isVisible)
        {
            if (!session.PresentationScoreboardEnabled)
                throw new InvalidOperationException("The presentation scoreboard is disabled in the quiz settings.");
            EnsureLeaderboardCanBeShown(session);
        }
        session.IsScoreboardVisible = isVisible;
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> SetAutoAdvancePausedAsync(string pin, bool isPaused, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (!session.AutomaticallyAdvanceAfterTimeout)
            throw new InvalidOperationException("Automatic question progression is disabled for this quiz.");
        if (session.State is not (SessionState.QuestionClosed or SessionState.Leaderboard))
            throw new InvalidOperationException("Automatic progression can only be paused while reviewing a question result.");
        var result = await GetCurrentQuestionResultAsync(session, cancellationToken);
        if (!isPaused && result?.RevealStatus == QuestionWinnerRevealStatus.Pending)
            throw new InvalidOperationException("Reveal or skip the fastest-answer announcement before resuming automatic progression.");

        session.IsAutoAdvancePaused = isPaused;
        session.AutoAdvanceAtUtc = isPaused ? null : clock.GetUtcNow().UtcDateTime.AddSeconds(GetCurrentPhaseDelaySeconds(session));
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<GameSnapshotDto> SetAnswerChartVisibilityAsync(string pin, bool isVisible, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State is not (SessionState.QuestionClosed or SessionState.Leaderboard))
            throw new InvalidOperationException("Close the current question before showing the answer chart.");
        if (isVisible && !session.ShowAnswerDistributionChart)
            throw new InvalidOperationException("The answer chart is disabled in the quiz settings.");
        session.IsAnswerChartVisible = isVisible;
        if (isVisible) session.ProjectorPhase = ProjectorPhase.AnswerDistribution;
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ProcessDueAutoAdvanceAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var sessions = await db.LiveSessions
            .Include(x => x.Quiz).ThenInclude(x => x!.Questions.OrderBy(q => q.SortOrder)).ThenInclude(x => x.Options.OrderBy(o => o.SortOrder))
            .Where(x => x.State == SessionState.QuestionOpen ||
                        x.AutomaticallyAdvanceAfterTimeout &&
                        !x.IsAutoAdvancePaused &&
                        x.AutoAdvanceAtUtc != null &&
                        x.AutoAdvanceAtUtc <= now)
            .ToListAsync(cancellationToken);
        var changedPins = new List<string>();

        foreach (var session in sessions)
        {
            if (session.State == SessionState.QuestionOpen)
            {
                var question = GetQuestions(session)[session.CurrentQuestionIndex];
                if (session.CurrentQuestionStartedAtUtc!.Value.AddSeconds(question.TimerSeconds) > now) continue;
                await CloseCurrentQuestionAsync(session, cancellationToken);
                changedPins.Add(session.Pin);
                continue;
            }

            if (session.AutomaticallyAdvanceAfterTimeout &&
                !session.IsAutoAdvancePaused &&
                session.AutoAdvanceAtUtc is not null &&
                session.AutoAdvanceAtUtc <= now &&
                session.State is SessionState.QuestionClosed or SessionState.Leaderboard)
            {
                await AdvanceProjectorPhaseAsync(session, cancellationToken);
                changedPins.Add(session.Pin);
            }
        }

        if (changedPins.Count > 0) await db.SaveChangesAsync(cancellationToken);
        return changedPins.Distinct().ToList();
    }

    public async Task<AnswerReceiptDto> SubmitAnswerAsync(string pin, string connectionId, int answerOptionId, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.State != SessionState.QuestionOpen || session.CurrentQuestionStartedAtUtc is null)
            throw new InvalidOperationException("Answers are not being accepted right now.");

        var question = GetQuestions(session)[session.CurrentQuestionIndex];
        var now = clock.GetUtcNow().UtcDateTime;
        var elapsed = (int)Math.Max(0, (now - session.CurrentQuestionStartedAtUtc.Value).TotalMilliseconds);
        if (elapsed > question.TimerSeconds * 1000) throw new InvalidOperationException("Time is up for this question.");

        var participant = await db.Participants.SingleOrDefaultAsync(
            x => x.LiveSessionId == session.Id && x.ConnectionId == connectionId, cancellationToken)
            ?? throw new InvalidOperationException("Join the game before answering.");
        if (participant.EligibleFromQuestionIndex > session.CurrentQuestionIndex)
            throw new InvalidOperationException("You joined during this question. Scoring starts with the next question.");
        var option = question.Options.SingleOrDefault(x => x.Id == answerOptionId)
            ?? throw new InvalidOperationException("That answer option does not belong to the current question.");
        if (await db.SubmittedAnswers.AnyAsync(x => x.ParticipantId == participant.Id && x.QuestionId == question.Id, cancellationToken))
            throw new InvalidOperationException("Only one answer is allowed per question.");

        var points = option.IsCorrect ? session.ScoringMode switch
        {
            ScoringMode.Standard => question.BasePoints,
            ScoringMode.SpeedBased => CalculatePoints(question.BasePoints, question.TimerSeconds, elapsed),
            _ => 0
        } : 0;
        participant.Score += points;
        db.SubmittedAnswers.Add(new SubmittedAnswer
        {
            ParticipantId = participant.Id,
            QuestionId = question.Id,
            AnswerOptionId = option.Id,
            IsCorrect = option.IsCorrect,
            PointsAwarded = points,
            ResponseMilliseconds = elapsed,
            AnsweredAtUtc = now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("Only one answer is allowed per question.");
        }
        return new AnswerReceiptDto(option.IsCorrect, points, participant.Score);
    }

    public async Task<int> GetAnswerCountAsync(string pin, CancellationToken cancellationToken = default)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        if (session.CurrentQuestionIndex < 0) return 0;
        var questionId = GetQuestions(session)[session.CurrentQuestionIndex].Id;
        return await db.SubmittedAnswers.CountAsync(x => x.QuestionId == questionId && x.Participant!.LiveSessionId == session.Id, cancellationToken);
    }

    public static int CalculatePoints(int basePoints, int timerSeconds, int responseMilliseconds)
    {
        if (basePoints <= 0 || timerSeconds <= 0) return 0;
        var remainingRatio = Math.Clamp(1d - responseMilliseconds / (timerSeconds * 1000d), 0d, 1d);
        return (int)Math.Round(basePoints * (0.5d + 0.5d * remainingRatio), MidpointRounding.AwayFromZero);
    }

    private async Task<GameSnapshotDto> RevealQuestionWinnerAsync(
        string pin,
        QuestionWinnerRevealStatus revealStatus,
        CancellationToken cancellationToken)
    {
        var session = await LoadSessionAsync(pin, cancellationToken);
        var result = await RequirePendingManualResultAsync(session, cancellationToken);
        result.RevealStatus = revealStatus;
        result.RevealedAtUtc = clock.GetUtcNow().UtcDateTime;
        if (!session.AutomaticallyAdvanceAfterTimeout) session.ProjectorPhase = ProjectorPhase.Winner;
        ScheduleAfterWinnerDecision(session);
        await db.SaveChangesAsync(cancellationToken);
        return await CreateSnapshotAsync(session, SnapshotAudience.Host, cancellationToken);
    }

    private async Task<LiveQuestionResult> RequirePendingManualResultAsync(LiveSession session, CancellationToken cancellationToken)
    {
        if (session.State is not (SessionState.QuestionClosed or SessionState.Leaderboard))
            throw new InvalidOperationException("Close the current question before revealing its fastest guests.");
        if (session.QuestionWinnerAnnouncementMode != QuestionWinnerAnnouncementMode.ManualReveal)
            throw new InvalidOperationException("This quiz does not allow manual fastest-answer announcements.");
        var result = await GetCurrentQuestionResultAsync(session, cancellationToken)
            ?? throw new InvalidOperationException("The question result was not found.");
        if (result.RevealStatus != QuestionWinnerRevealStatus.Pending)
            throw new InvalidOperationException("This question announcement has already been handled.");
        return result;
    }

    private async Task<LiveQuestionResult> CreateQuestionResultAsync(LiveSession session, CancellationToken cancellationToken)
    {
        var existing = await GetCurrentQuestionResultAsync(session, cancellationToken);
        if (existing is not null) return existing;

        var question = GetQuestions(session)[session.CurrentQuestionIndex];
        var deadline = session.CurrentQuestionStartedAtUtc!.Value.AddSeconds(question.TimerSeconds);
        var candidates = await db.SubmittedAnswers
            .Include(x => x.Participant)
            .Where(x => x.QuestionId == question.Id &&
                        x.Participant!.LiveSessionId == session.Id &&
                        x.Participant.EligibleFromQuestionIndex <= session.CurrentQuestionIndex &&
                        x.IsCorrect &&
                        x.ResponseMilliseconds <= question.TimerSeconds * 1000 &&
                        x.AnsweredAtUtc <= deadline)
            .OrderBy(x => x.ResponseMilliseconds)
            .ThenBy(x => x.AnsweredAtUtc)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var revealStatus = session.QuestionWinnerAnnouncementMode switch
        {
            QuestionWinnerAnnouncementMode.AutomaticReveal => QuestionWinnerRevealStatus.RevealedTopThree,
            QuestionWinnerAnnouncementMode.Hidden => QuestionWinnerRevealStatus.Hidden,
            _ => QuestionWinnerRevealStatus.Pending
        };
        var result = new LiveQuestionResult
        {
            LiveSessionId = session.Id,
            QuestionId = question.Id,
            CorrectAnswerCount = candidates.Count,
            RevealStatus = revealStatus,
            RevealedAtUtc = revealStatus == QuestionWinnerRevealStatus.RevealedTopThree ? clock.GetUtcNow().UtcDateTime : null,
            Placements = candidates.Take(3).Select((answer, index) => new QuestionWinnerPlacement
            {
                ParticipantId = answer.ParticipantId,
                SubmittedAnswerId = answer.Id,
                Placement = index + 1,
                ResponseMilliseconds = answer.ResponseMilliseconds
            }).ToList()
        };
        db.LiveQuestionResults.Add(result);
        return result;
    }

    private Task<LiveQuestionResult?> GetCurrentQuestionResultAsync(LiveSession session, CancellationToken cancellationToken)
    {
        if (session.CurrentQuestionIndex < 0) return Task.FromResult<LiveQuestionResult?>(null);
        var questionId = GetQuestions(session)[session.CurrentQuestionIndex].Id;
        return db.LiveQuestionResults.Include(x => x.Placements).ThenInclude(x => x.Participant)
            .SingleOrDefaultAsync(x => x.LiveSessionId == session.Id && x.QuestionId == questionId, cancellationToken);
    }

    private async Task<LiveSession> LoadSessionAsync(string pin, CancellationToken cancellationToken)
    {
        return await db.LiveSessions
            .Include(x => x.Quiz).ThenInclude(x => x!.Questions.OrderBy(q => q.SortOrder)).ThenInclude(x => x.Options.OrderBy(o => o.SortOrder))
            .SingleOrDefaultAsync(x => x.Pin == pin, cancellationToken)
            ?? throw new InvalidOperationException("Game PIN was not found.");
    }

    private async Task<GameSnapshotDto> CreateSnapshotAsync(LiveSession session, SnapshotAudience audience, CancellationToken cancellationToken)
    {
        var participants = await db.Participants.Include(x => x.SubmittedAnswers)
            .Where(x => x.LiveSessionId == session.Id).ToListAsync(cancellationToken);
        var rankedParticipants = RankParticipants(participants, session.ScoringMode);
        var fullLeaderboard = rankedParticipants.Select((x, index) => new LeaderboardEntryDto(
            index + 1, x.Participant.Nickname, x.Participant.Score, x.CorrectAnswerCount,
            x.CumulativeCorrectResponseMilliseconds, CreateLeaderboardMetric(x, session.ScoringMode))).Take(10).ToList();
        var quiz = session.Quiz!;
        var leaderboard = CanIncludeLeaderboard(session, audience) ? fullLeaderboard : [];
        QuestionDto? questionDto = null;
        QuestionWinnerDto? questionWinner = null;
        IReadOnlyList<AnswerDistributionEntryDto> answerDistribution = [];

        if (session.CurrentQuestionIndex >= 0)
        {
            var question = GetQuestions(session)[session.CurrentQuestionIndex];
            var revealAnswers = session.State is SessionState.QuestionClosed or SessionState.Leaderboard or SessionState.Completed;
            var includePublicFeedback = audience == SnapshotAudience.Host || session.ShowCorrectAnswerFeedback;
            var counts = revealAnswers
                ? await db.SubmittedAnswers.Where(x => x.QuestionId == question.Id && x.Participant!.LiveSessionId == session.Id)
                    .GroupBy(x => x.AnswerOptionId).Select(x => new { OptionId = x.Key, Count = x.Count() })
                    .ToDictionaryAsync(x => x.OptionId, x => x.Count, cancellationToken)
                : [];
            var hideQuestionFromGuest = audience == SnapshotAudience.Guest &&
                                        session.GuestQuestionDisplayMode == GuestQuestionDisplayMode.ProjectorOnly;
            questionDto = new QuestionDto(question.Id, hideQuestionFromGuest ? "Choose your answer" : question.Text,
                hideQuestionFromGuest ? null : question.ImagePath, question.TimerSeconds, question.BasePoints,
                GetOptions(session, question).Select(x => new OptionDto(x.Id, hideQuestionFromGuest ? "" : x.Text,
                    revealAnswers && includePublicFeedback ? x.IsCorrect : null,
                    revealAnswers && audience == SnapshotAudience.Host ? counts.GetValueOrDefault(x.Id) : 0)).ToList());

            var result = await GetCurrentQuestionResultAsync(session, cancellationToken);
            questionWinner = CreateQuestionWinnerDto(result, audience,
                audience != SnapshotAudience.Display || session.ProjectorPhase == ProjectorPhase.Winner);
            if (revealAnswers && (audience == SnapshotAudience.Host ||
                audience == SnapshotAudience.Display &&
                session.ProjectorPhase == ProjectorPhase.AnswerDistribution &&
                session.ShowAnswerDistributionChart && session.IsAnswerChartVisible))
            {
                var options = GetOptions(session, question);
                var totalAnswers = counts.Values.Sum();
                answerDistribution = options.Select((option, index) => new AnswerDistributionEntryDto(
                    option.Id, ((char)('A' + index)).ToString(), option.Text,
                    counts.GetValueOrDefault(option.Id),
                    totalAnswers == 0 ? 0 : (int)Math.Round(counts.GetValueOrDefault(option.Id) * 100d / totalAnswers),
                    option.IsCorrect)).ToList();
            }
        }

        return new GameSnapshotDto(session.Pin, session.State.ToString(), quiz.Title, session.IsJoinLocked,
            participants.Count, participants.Count(x => x.IsConnected), session.CurrentQuestionIndex + 1,
            GetQuestions(session).Count, AsUtc(session.CurrentQuestionStartedAtUtc), questionDto, leaderboard, questionWinner,
            session.QuestionWinnerAnnouncementMode.ToString(), session.LeaderboardAnnouncementMode.ToString(),
            session.PresentationScoreboardEnabled, session.IsScoreboardVisible, CanShowScoreboard(session),
            session.AutomaticallyAdvanceAfterTimeout, session.AutoAdvanceDelaySeconds,
            session.AnswerDistributionDisplaySeconds, session.RoundWinnerDisplaySeconds,
            session.LeaderboardDisplaySeconds, session.ProjectorPhase.ToString(),
            session.IsAutoAdvancePaused, AsUtc(session.AutoAdvanceAtUtc), session.ScoringMode.ToString(),
            session.AllowLateJoining, session.MaximumGuestCount, session.ShowCorrectAnswerFeedback,
            session.GuestQuestionDisplayMode.ToString(), session.ShowParticipantListOnDisplay,
            audience == SnapshotAudience.Display && session.ShowParticipantListOnDisplay && session.State == SessionState.Lobby
                ? participants.Select(x => x.Nickname).ToList()
                : [], session.ShowAnswerDistributionChart, session.IsAnswerChartVisible,
            session.WinnerRevealAnimation.ToString(), answerDistribution);
    }

    private static List<RankedParticipant> RankParticipants(IReadOnlyList<Participant> participants, ScoringMode scoringMode)
    {
        var ranked = participants.Select(participant =>
        {
            var correctAnswers = participant.SubmittedAnswers.Where(x => x.IsCorrect).ToList();
            return new RankedParticipant(participant, correctAnswers.Count,
                correctAnswers.Sum(x => x.ResponseMilliseconds),
                correctAnswers.Count == 0 ? DateTime.MaxValue : correctAnswers.Max(x => x.AnsweredAtUtc));
        });
        return (scoringMode == ScoringMode.Standard
                ? ranked.OrderByDescending(x => x.Participant.Score)
                    .ThenByDescending(x => x.CorrectAnswerCount)
                    .ThenBy(x => x.CumulativeCorrectResponseMilliseconds)
                : ranked.OrderByDescending(x => x.CorrectAnswerCount)
                    .ThenBy(x => x.CumulativeCorrectResponseMilliseconds))
            .ThenBy(x => x.LastCorrectAnswerAtUtc)
            .ThenBy(x => x.Participant.Id)
            .ToList();
    }

    private static string CreateLeaderboardMetric(RankedParticipant participant, ScoringMode scoringMode) =>
        scoringMode == ScoringMode.SpeedBased
            ? $"{participant.CorrectAnswerCount} correct - {participant.CumulativeCorrectResponseMilliseconds / 1000d:0.00} sec"
            : scoringMode == ScoringMode.NoPoints
                ? $"{participant.CorrectAnswerCount} correct"
                : $"{participant.Participant.Score} pts";

    private sealed record RankedParticipant(
        Participant Participant,
        int CorrectAnswerCount,
        int CumulativeCorrectResponseMilliseconds,
        DateTime LastCorrectAnswerAtUtc);

    private static DateTime? AsUtc(DateTime? value) =>
        value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);

    private static QuestionWinnerDto? CreateQuestionWinnerDto(
        LiveQuestionResult? result,
        SnapshotAudience audience,
        bool isPubliclyVisible)
    {
        if (result is null) return null;
        if (audience == SnapshotAudience.Display && !isPubliclyVisible) return null;
        var includePlacements = audience == SnapshotAudience.Host ||
            result.RevealStatus is QuestionWinnerRevealStatus.RevealedFastestOnly or QuestionWinnerRevealStatus.RevealedTopThree;
        if (!includePlacements) return audience == SnapshotAudience.Host
            ? new QuestionWinnerDto(result.RevealStatus.ToString(), result.CorrectAnswerCount, [])
            : null;

        var placementLimit = result.RevealStatus == QuestionWinnerRevealStatus.RevealedFastestOnly ? 1 : 3;
        var placements = result.Placements.OrderBy(x => x.Placement).Take(placementLimit)
            .Select(x => new QuestionWinnerPlacementDto(x.Placement, x.Participant!.Nickname, x.ResponseMilliseconds)).ToList();
        return new QuestionWinnerDto(result.RevealStatus.ToString(), result.CorrectAnswerCount, placements);
    }

    private static bool CanIncludeLeaderboard(LiveSession session, SnapshotAudience audience)
    {
        if (audience == SnapshotAudience.Host || session.State == SessionState.Completed) return true;
        if (session.LeaderboardAnnouncementMode != LeaderboardAnnouncementMode.AfterEachQuestion) return false;
        return audience switch
        {
            SnapshotAudience.Guest => session.State == SessionState.Leaderboard,
            SnapshotAudience.Display => session.State == SessionState.Leaderboard &&
                                        session.ProjectorPhase == ProjectorPhase.Leaderboard &&
                                        session.PresentationScoreboardEnabled &&
                                        session.IsScoreboardVisible,
            _ => false
        };
    }

    private static bool CanShowScoreboard(LiveSession session) =>
        session.State == SessionState.Completed ||
        session.LeaderboardAnnouncementMode == LeaderboardAnnouncementMode.AfterEachQuestion &&
        session.State is SessionState.QuestionClosed or SessionState.Leaderboard;

    private static void EnsureLeaderboardCanBeShown(LiveSession session)
    {
        if (!CanShowScoreboard(session))
            throw new InvalidOperationException("Rankings are locked until the quiz is completed.");
    }

    private void OpenCurrentQuestion(LiveSession session)
    {
        session.State = SessionState.QuestionOpen;
        session.IsScoreboardVisible = false;
        session.IsAnswerChartVisible = false;
        session.IsAutoAdvancePaused = false;
        session.AutoAdvanceAtUtc = null;
        session.ProjectorPhase = ProjectorPhase.Question;
        session.CurrentQuestionStartedAtUtc = clock.GetUtcNow().UtcDateTime;
    }

    private async Task CloseCurrentQuestionAsync(LiveSession session, CancellationToken cancellationToken)
    {
        session.State = SessionState.QuestionClosed;
        session.IsAnswerChartVisible = session.ShowAnswerDistributionChart;
        session.ProjectorPhase = session.ShowAnswerDistributionChart
            ? ProjectorPhase.AnswerDistribution
            : ProjectorPhase.Winner;
        var result = await CreateQuestionResultAsync(session, cancellationToken);
        session.AutoAdvanceAtUtc = null;
        session.IsAutoAdvancePaused = false;
        if (!session.AutomaticallyAdvanceAfterTimeout) return;
        if (result.RevealStatus == QuestionWinnerRevealStatus.Pending)
        {
            session.IsAutoAdvancePaused = true;
            return;
        }
        SchedulePresentationPhase(session);
    }

    private async Task AdvanceToNextQuestionAsync(LiveSession session, CancellationToken cancellationToken)
    {
        var result = await GetCurrentQuestionResultAsync(session, cancellationToken);
        if (result?.RevealStatus == QuestionWinnerRevealStatus.Pending) result.RevealStatus = QuestionWinnerRevealStatus.Skipped;
        session.AutoAdvanceAtUtc = null;
        session.IsAutoAdvancePaused = false;

        if (session.CurrentQuestionIndex + 1 >= GetQuestions(session).Count)
        {
            session.State = SessionState.Completed;
            session.IsScoreboardVisible = true;
            session.ProjectorPhase = ProjectorPhase.Podium;
            session.CompletedAtUtc = clock.GetUtcNow().UtcDateTime;
            return;
        }

        session.CurrentQuestionIndex++;
        OpenCurrentQuestion(session);
    }

    private void ScheduleAfterWinnerDecision(LiveSession session)
    {
        if (!session.AutomaticallyAdvanceAfterTimeout) return;
        SchedulePresentationPhase(session);
    }

    private async Task AdvanceProjectorPhaseAsync(LiveSession session, CancellationToken cancellationToken)
    {
        if (session.ProjectorPhase == ProjectorPhase.AnswerDistribution)
        {
            var result = await GetCurrentQuestionResultAsync(session, cancellationToken);
            session.ProjectorPhase = result?.RevealStatus is QuestionWinnerRevealStatus.RevealedFastestOnly or QuestionWinnerRevealStatus.RevealedTopThree
                ? ProjectorPhase.Winner
                : ProjectorPhase.Leaderboard;
            SchedulePresentationPhase(session);
            return;
        }
        if (session.ProjectorPhase == ProjectorPhase.Winner)
        {
            session.ProjectorPhase = ProjectorPhase.Leaderboard;
            SchedulePresentationPhase(session);
            return;
        }
        await AdvanceToNextQuestionAsync(session, cancellationToken);
    }

    private void SchedulePresentationPhase(LiveSession session)
    {
        if (session.ProjectorPhase == ProjectorPhase.Leaderboard)
        {
            if (session.LeaderboardAnnouncementMode == LeaderboardAnnouncementMode.AfterEachQuestion)
            {
                session.State = SessionState.Leaderboard;
                session.IsScoreboardVisible = session.PresentationScoreboardEnabled;
            }
            else
            {
                session.IsScoreboardVisible = false;
            }
        }
        session.IsAutoAdvancePaused = false;
        session.AutoAdvanceAtUtc = clock.GetUtcNow().UtcDateTime.AddSeconds(GetCurrentPhaseDelaySeconds(session));
    }

    private static int GetCurrentPhaseDelaySeconds(LiveSession session) => session.ProjectorPhase switch
    {
        ProjectorPhase.AnswerDistribution => session.AnswerDistributionDisplaySeconds,
        ProjectorPhase.Winner => session.RoundWinnerDisplaySeconds,
        ProjectorPhase.Leaderboard => session.LeaderboardDisplaySeconds,
        _ => session.AutoAdvanceDelaySeconds
    };

    private async Task<string> CreateUniquePinAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var pin = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            if (!await db.LiveSessions.AnyAsync(x => x.Pin == pin, cancellationToken)) return pin;
        }
        throw new InvalidOperationException("Could not allocate a game PIN. Try again.");
    }

    private static string NormalizeNickname(string nickname)
    {
        nickname = nickname.Trim();
        if (nickname.Length is < 2 or > 40) throw new InvalidOperationException("Nickname must contain 2 to 40 characters.");
        if (nickname.Any(char.IsControl)) throw new InvalidOperationException("Nickname contains invalid characters.");
        return nickname;
    }

    private static string CreateToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private static IReadOnlyList<Question> GetQuestions(LiveSession session)
    {
        var questions = session.Quiz!.Questions;
        if (string.IsNullOrWhiteSpace(session.QuestionOrderCsv)) return questions;
        var order = session.QuestionOrderCsv.Split(',').Select(int.Parse)
            .Select((id, index) => new { id, index }).ToDictionary(x => x.id, x => x.index);
        return questions.OrderBy(x => order.GetValueOrDefault(x.Id, int.MaxValue)).ThenBy(x => x.SortOrder).ToList();
    }

    private static IReadOnlyList<AnswerOption> GetOptions(LiveSession session, Question question) =>
        session.ShuffleAnswerOptions
            ? question.Options.OrderBy(x => (x.Id * 1103515245L + session.Id * 12345L) % int.MaxValue).ToList()
            : question.Options.OrderBy(x => x.SortOrder).ToList();

    private static void ValidateQuiz(Quiz quiz)
    {
        if (quiz.Questions.Count == 0) throw new InvalidOperationException("Add at least one question before launching the quiz.");
        foreach (var question in quiz.Questions)
        {
            if (question.Options.Count is < 2 or > 4) throw new InvalidOperationException("Each question must have 2 to 4 answer options.");
            if (question.Options.Count(x => x.IsCorrect) != 1) throw new InvalidOperationException("Each question must have exactly one correct answer.");
        }
    }
}
