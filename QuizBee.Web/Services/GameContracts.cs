using QuizBee.Web.Models;

namespace QuizBee.Web.Services;

public enum SnapshotAudience
{
    Host,
    Guest,
    Display
}

public sealed record OptionDto(int Id, string Text, bool? IsCorrect = null, int AnswerCount = 0);
public sealed record QuestionDto(int Id, string Text, string? ImagePath, int TimerSeconds, int BasePoints, IReadOnlyList<OptionDto> Options);
public sealed record LeaderboardEntryDto(
    int Rank,
    string Nickname,
    int Score,
    int CorrectAnswerCount,
    int CumulativeCorrectResponseMilliseconds,
    string DisplayMetric);
public sealed record QuestionWinnerPlacementDto(int Placement, string Nickname, int ResponseMilliseconds);
public sealed record QuestionWinnerDto(
    string RevealStatus,
    int CorrectAnswerCount,
    IReadOnlyList<QuestionWinnerPlacementDto> Placements);
public sealed record AnswerDistributionEntryDto(int OptionId, string Label, string Text, int AnswerCount, int Percentage, bool IsCorrect);
public sealed record GameSnapshotDto(
    string Pin,
    string State,
    string QuizTitle,
    bool IsJoinLocked,
    int PlayerCount,
    int ConnectedPlayerCount,
    int CurrentQuestionNumber,
    int TotalQuestions,
    DateTime? QuestionStartedAtUtc,
    QuestionDto? Question,
    IReadOnlyList<LeaderboardEntryDto> Leaderboard,
    QuestionWinnerDto? QuestionWinner,
    string QuestionWinnerAnnouncementMode,
    string LeaderboardAnnouncementMode,
    bool PresentationScoreboardEnabled,
    bool IsScoreboardVisible,
    bool CanShowScoreboard,
    bool AutomaticallyAdvanceAfterTimeout,
    int AutoAdvanceDelaySeconds,
    int AnswerDistributionDisplaySeconds,
    int RoundWinnerDisplaySeconds,
    int LeaderboardDisplaySeconds,
    string ProjectorPhase,
    bool IsAutoAdvancePaused,
    DateTime? AutoAdvanceAtUtc,
    string ScoringMode,
    bool AllowLateJoining,
    int MaximumGuestCount,
    bool ShowCorrectAnswerFeedback,
    string GuestQuestionDisplayMode,
    bool ShowParticipantListOnDisplay,
    IReadOnlyList<string> ParticipantNicknames,
    bool ShowAnswerDistributionChart,
    bool IsAnswerChartVisible,
    string WinnerRevealAnimation,
    IReadOnlyList<AnswerDistributionEntryDto> AnswerDistribution);
public sealed record JoinResultDto(int ParticipantId, string Nickname, string ReconnectToken, int PlayerCount, int EligibleFromQuestionNumber, GameSnapshotDto Snapshot);
public sealed record AnswerReceiptDto(bool IsCorrect, int PointsAwarded, int TotalScore);
public sealed record DisconnectResult(string Pin, int ConnectedPlayerCount);

public interface IGameService
{
    Task<LiveSession> CreateSessionAsync(int quizId, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> GetSnapshotAsync(string pin, SnapshotAudience audience = SnapshotAudience.Host, CancellationToken cancellationToken = default);
    Task<JoinResultDto> JoinAsync(string pin, string nickname, string connectionId, CancellationToken cancellationToken = default);
    Task<JoinResultDto> ReconnectAsync(string pin, string reconnectToken, string connectionId, CancellationToken cancellationToken = default);
    Task<DisconnectResult?> DisconnectAsync(string connectionId, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> StartAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> CloseQuestionAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> ShowLeaderboardAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> NextQuestionAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> AdvancePresentationAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> SetJoinLockAsync(string pin, bool isLocked, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> RevealFastestGuestAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> RevealTopThreeFastestAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> SkipQuestionWinnerRevealAsync(string pin, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> SetScoreboardVisibilityAsync(string pin, bool isVisible, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> SetAutoAdvancePausedAsync(string pin, bool isPaused, CancellationToken cancellationToken = default);
    Task<GameSnapshotDto> SetAnswerChartVisibilityAsync(string pin, bool isVisible, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ProcessDueAutoAdvanceAsync(CancellationToken cancellationToken = default);
    Task<AnswerReceiptDto> SubmitAnswerAsync(string pin, string connectionId, int answerOptionId, CancellationToken cancellationToken = default);
    Task<int> GetAnswerCountAsync(string pin, CancellationToken cancellationToken = default);
}
