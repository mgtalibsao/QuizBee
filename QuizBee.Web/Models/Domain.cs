using System.ComponentModel.DataAnnotations;

namespace QuizBee.Web.Models;

public enum SessionState
{
    Lobby,
    QuestionOpen,
    QuestionClosed,
    Leaderboard,
    Completed
}

public enum ProjectorPhase
{
    Lobby,
    Question,
    AnswerDistribution,
    Winner,
    Leaderboard,
    Podium
}

public enum QuestionWinnerAnnouncementMode
{
    ManualReveal,
    AutomaticReveal,
    Hidden
}

public enum LeaderboardAnnouncementMode
{
    AfterEachQuestion,
    EndOfQuizOnly
}

public enum ScoringMode
{
    Standard,
    SpeedBased,
    NoPoints
}

public enum GuestQuestionDisplayMode
{
    BothDevices,
    ProjectorOnly
}

public enum WinnerRevealAnimation
{
    Celebration,
    Subtle,
    None
}

public enum QuestionWinnerRevealStatus
{
    Pending,
    RevealedFastestOnly,
    RevealedTopThree,
    Skipped,
    Hidden
}

public sealed class AppUser
{
    public int Id { get; set; }
    [MaxLength(80)] public required string Username { get; set; }
    public required string PasswordHash { get; set; }
    [MaxLength(20)] public string Role { get; set; } = "Host";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Quiz
{
    public int Id { get; set; }
    [MaxLength(160)] public required string Title { get; set; }
    [MaxLength(600)] public string? Description { get; set; }
    public bool IsArchived { get; set; }
    public QuestionWinnerAnnouncementMode QuestionWinnerAnnouncementMode { get; set; } = QuestionWinnerAnnouncementMode.ManualReveal;
    public LeaderboardAnnouncementMode LeaderboardAnnouncementMode { get; set; } = LeaderboardAnnouncementMode.AfterEachQuestion;
    public bool PresentationScoreboardEnabled { get; set; } = true;
    public bool AutomaticallyAdvanceAfterTimeout { get; set; }
    public int AutoAdvanceDelaySeconds { get; set; } = 5;
    public int AnswerDistributionDisplaySeconds { get; set; } = 5;
    public int RoundWinnerDisplaySeconds { get; set; } = 4;
    public int LeaderboardDisplaySeconds { get; set; } = 5;
    public ScoringMode ScoringMode { get; set; } = ScoringMode.Standard;
    public bool AllowDuplicateNicknames { get; set; }
    public bool AllowLateJoining { get; set; } = true;
    public int MaximumGuestCount { get; set; } = 200;
    public bool ShowParticipantListOnDisplay { get; set; } = true;
    public bool ShowCorrectAnswerFeedback { get; set; } = true;
    public GuestQuestionDisplayMode GuestQuestionDisplayMode { get; set; } = GuestQuestionDisplayMode.BothDevices;
    public bool ShuffleQuestionOrder { get; set; }
    public bool ShuffleAnswerOptions { get; set; }
    public bool ShowAnswerDistributionChart { get; set; } = true;
    public WinnerRevealAnimation WinnerRevealAnimation { get; set; } = WinnerRevealAnimation.Celebration;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<Question> Questions { get; set; } = [];
}

public sealed class Question
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    [MaxLength(500)] public required string Text { get; set; }
    [MaxLength(260)] public string? ImagePath { get; set; }
    public int SortOrder { get; set; }
    public int TimerSeconds { get; set; } = 20;
    public int BasePoints { get; set; } = 1000;
    public List<AnswerOption> Options { get; set; } = [];
}

public sealed class AnswerOption
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    [MaxLength(240)] public required string Text { get; set; }
    public bool IsCorrect { get; set; }
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
}

public sealed class LiveSession
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    [MaxLength(8)] public required string Pin { get; set; }
    public SessionState State { get; set; } = SessionState.Lobby;
    public bool IsJoinLocked { get; set; }
    public bool IsScoreboardVisible { get; set; }
    public bool IsAutoAdvancePaused { get; set; }
    public DateTime? AutoAdvanceAtUtc { get; set; }
    public QuestionWinnerAnnouncementMode QuestionWinnerAnnouncementMode { get; set; } = QuestionWinnerAnnouncementMode.ManualReveal;
    public LeaderboardAnnouncementMode LeaderboardAnnouncementMode { get; set; } = LeaderboardAnnouncementMode.AfterEachQuestion;
    public bool PresentationScoreboardEnabled { get; set; } = true;
    public bool AutomaticallyAdvanceAfterTimeout { get; set; }
    public int AutoAdvanceDelaySeconds { get; set; } = 5;
    public int AnswerDistributionDisplaySeconds { get; set; } = 5;
    public int RoundWinnerDisplaySeconds { get; set; } = 4;
    public int LeaderboardDisplaySeconds { get; set; } = 5;
    public ProjectorPhase ProjectorPhase { get; set; } = ProjectorPhase.Lobby;
    public ScoringMode ScoringMode { get; set; } = ScoringMode.Standard;
    public bool AllowDuplicateNicknames { get; set; }
    public bool AllowLateJoining { get; set; } = true;
    public int MaximumGuestCount { get; set; } = 200;
    public bool ShowParticipantListOnDisplay { get; set; } = true;
    public bool ShowCorrectAnswerFeedback { get; set; } = true;
    public GuestQuestionDisplayMode GuestQuestionDisplayMode { get; set; } = GuestQuestionDisplayMode.BothDevices;
    public bool ShuffleAnswerOptions { get; set; }
    public bool ShowAnswerDistributionChart { get; set; } = true;
    public bool IsAnswerChartVisible { get; set; }
    public WinnerRevealAnimation WinnerRevealAnimation { get; set; } = WinnerRevealAnimation.Celebration;
    [MaxLength(4000)] public string? QuestionOrderCsv { get; set; }
    public int CurrentQuestionIndex { get; set; } = -1;
    public DateTime? CurrentQuestionStartedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public List<Participant> Participants { get; set; } = [];
    public List<LiveQuestionResult> QuestionResults { get; set; } = [];
}

public sealed class Participant
{
    public int Id { get; set; }
    public int LiveSessionId { get; set; }
    public LiveSession? LiveSession { get; set; }
    [MaxLength(40)] public required string Nickname { get; set; }
    [MaxLength(64)] public required string ReconnectTokenHash { get; set; }
    [MaxLength(160)] public string? ConnectionId { get; set; }
    public int Score { get; set; }
    public int EligibleFromQuestionIndex { get; set; }
    public bool IsConnected { get; set; } = true;
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
    public List<SubmittedAnswer> SubmittedAnswers { get; set; } = [];
}

public sealed class SubmittedAnswer
{
    public int Id { get; set; }
    public int ParticipantId { get; set; }
    public Participant? Participant { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public int AnswerOptionId { get; set; }
    public AnswerOption? AnswerOption { get; set; }
    public bool IsCorrect { get; set; }
    public int PointsAwarded { get; set; }
    public int ResponseMilliseconds { get; set; }
    public DateTime AnsweredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class LiveQuestionResult
{
    public int Id { get; set; }
    public int LiveSessionId { get; set; }
    public LiveSession? LiveSession { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public QuestionWinnerRevealStatus RevealStatus { get; set; } = QuestionWinnerRevealStatus.Pending;
    public int CorrectAnswerCount { get; set; }
    public DateTime? RevealedAtUtc { get; set; }
    public List<QuestionWinnerPlacement> Placements { get; set; } = [];
}

public sealed class QuestionWinnerPlacement
{
    public int Id { get; set; }
    public int LiveQuestionResultId { get; set; }
    public LiveQuestionResult? LiveQuestionResult { get; set; }
    public int ParticipantId { get; set; }
    public Participant? Participant { get; set; }
    public int SubmittedAnswerId { get; set; }
    public SubmittedAnswer? SubmittedAnswer { get; set; }
    public int Placement { get; set; }
    public int ResponseMilliseconds { get; set; }
}
