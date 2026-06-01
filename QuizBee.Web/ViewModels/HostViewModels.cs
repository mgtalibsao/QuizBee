using System.ComponentModel.DataAnnotations;
using QuizBee.Web.Models;

namespace QuizBee.Web.ViewModels;

public sealed class QuizFormViewModel
{
    [Required, MaxLength(160)] public string Title { get; set; } = "";
    [MaxLength(600)] public string? Description { get; set; }
    public QuestionWinnerAnnouncementMode QuestionWinnerAnnouncementMode { get; set; } = QuestionWinnerAnnouncementMode.ManualReveal;
    public LeaderboardAnnouncementMode LeaderboardAnnouncementMode { get; set; } = LeaderboardAnnouncementMode.AfterEachQuestion;
    public bool PresentationScoreboardEnabled { get; set; } = true;
    public bool AutomaticallyAdvanceAfterTimeout { get; set; }
    [Range(3, 15)] public int AutoAdvanceDelaySeconds { get; set; } = 5;
    [Range(3, 15)] public int AnswerDistributionDisplaySeconds { get; set; } = 5;
    [Range(2, 10)] public int RoundWinnerDisplaySeconds { get; set; } = 4;
    [Range(3, 15)] public int LeaderboardDisplaySeconds { get; set; } = 5;
    public ScoringMode ScoringMode { get; set; } = ScoringMode.Standard;
    public bool AllowDuplicateNicknames { get; set; }
    public bool AllowLateJoining { get; set; } = true;
    [Range(1, 1000)] public int MaximumGuestCount { get; set; } = 200;
    public bool ShowParticipantListOnDisplay { get; set; } = true;
    public bool ShowCorrectAnswerFeedback { get; set; } = true;
    public GuestQuestionDisplayMode GuestQuestionDisplayMode { get; set; } = GuestQuestionDisplayMode.BothDevices;
    public bool ShuffleQuestionOrder { get; set; }
    public bool ShuffleAnswerOptions { get; set; }
    public bool ShowAnswerDistributionChart { get; set; } = true;
    public WinnerRevealAnimation WinnerRevealAnimation { get; set; } = WinnerRevealAnimation.Celebration;
}

public sealed class QuestionFormViewModel
{
    public int? Id { get; set; }
    [Required, MaxLength(500)] public string Text { get; set; } = "";
    [Range(5, 180)] public int TimerSeconds { get; set; } = 20;
    [Range(100, 5000)] public int BasePoints { get; set; } = 1000;
    [Required] public List<string> Options { get; set; } = ["", "", "", ""];
    [Range(0, 3)] public int CorrectOptionIndex { get; set; }
    public IFormFile? Image { get; set; }
    public string? ExistingImagePath { get; set; }
}

public sealed class QuizEditViewModel
{
    public required Quiz Quiz { get; set; }
    public QuestionFormViewModel NewQuestion { get; set; } = new();
}

public sealed class LiveHostViewModel
{
    public required string Pin { get; set; }
    public required string QuizTitle { get; set; }
    public required string JoinUrl { get; set; }
}

public sealed class DisplayViewModel
{
    public required string Pin { get; set; }
    public required string QuizTitle { get; set; }
    public required string JoinUrl { get; set; }
}
