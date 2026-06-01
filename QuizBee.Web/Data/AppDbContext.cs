using Microsoft.EntityFrameworkCore;
using QuizBee.Web.Models;

namespace QuizBee.Web.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerOption> AnswerOptions => Set<AnswerOption>();
    public DbSet<LiveSession> LiveSessions => Set<LiveSession>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<SubmittedAnswer> SubmittedAnswers => Set<SubmittedAnswer>();
    public DbSet<LiveQuestionResult> LiveQuestionResults => Set<LiveQuestionResult>();
    public DbSet<QuestionWinnerPlacement> QuestionWinnerPlacements => Set<QuestionWinnerPlacement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>().HasIndex(x => x.Username).IsUnique();
        modelBuilder.Entity<LiveSession>().HasIndex(x => x.Pin).IsUnique();
        modelBuilder.Entity<Participant>().HasIndex(x => new { x.LiveSessionId, x.Nickname });
        modelBuilder.Entity<SubmittedAnswer>().HasIndex(x => new { x.ParticipantId, x.QuestionId }).IsUnique();
        modelBuilder.Entity<LiveQuestionResult>().HasIndex(x => new { x.LiveSessionId, x.QuestionId }).IsUnique();
        modelBuilder.Entity<QuestionWinnerPlacement>().HasIndex(x => new { x.LiveQuestionResultId, x.Placement }).IsUnique();
        modelBuilder.Entity<QuestionWinnerPlacement>().HasIndex(x => x.SubmittedAnswerId).IsUnique();
        modelBuilder.Entity<AnswerOption>().HasQueryFilter(x => !x.IsArchived);

        modelBuilder.Entity<Quiz>()
            .HasMany(x => x.Questions)
            .WithOne(x => x.Quiz)
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Question>()
            .HasMany(x => x.Options)
            .WithOne(x => x.Question)
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<LiveSession>()
            .HasMany(x => x.Participants)
            .WithOne(x => x.LiveSession)
            .HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Participant>()
            .HasMany(x => x.SubmittedAnswers)
            .WithOne(x => x.Participant)
            .HasForeignKey(x => x.ParticipantId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<SubmittedAnswer>()
            .HasOne(x => x.Question)
            .WithMany()
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<SubmittedAnswer>()
            .HasOne(x => x.AnswerOption)
            .WithMany()
            .HasForeignKey(x => x.AnswerOptionId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<LiveSession>()
            .HasMany(x => x.QuestionResults)
            .WithOne(x => x.LiveSession)
            .HasForeignKey(x => x.LiveSessionId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<LiveQuestionResult>()
            .HasOne(x => x.Question)
            .WithMany()
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<LiveQuestionResult>()
            .HasMany(x => x.Placements)
            .WithOne(x => x.LiveQuestionResult)
            .HasForeignKey(x => x.LiveQuestionResultId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<QuestionWinnerPlacement>()
            .HasOne(x => x.Participant)
            .WithMany()
            .HasForeignKey(x => x.ParticipantId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<QuestionWinnerPlacement>()
            .HasOne(x => x.SubmittedAnswer)
            .WithMany()
            .HasForeignKey(x => x.SubmittedAnswerId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
