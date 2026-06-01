using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuizBee.Web.Data;
using QuizBee.Web.Models;

namespace QuizBee.Web.Services;

public sealed class SeedService(AppDbContext db, IConfiguration configuration, ILogger<SeedService> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (configuration.GetValue("Database:Initialize", false))
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var username = Environment.GetEnvironmentVariable("QUIZBEE_SEED_ADMIN_USERNAME");
        var password = Environment.GetEnvironmentVariable("QUIZBEE_SEED_ADMIN_PASSWORD");
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) return;
        var allowWeakSeedPassword = string.Equals(
            Environment.GetEnvironmentVariable("QUIZBEE_ALLOW_WEAK_SEED_PASSWORD"), "true", StringComparison.OrdinalIgnoreCase);
        if (password.Length < 12 && !allowWeakSeedPassword)
            throw new InvalidOperationException("QUIZBEE_SEED_ADMIN_PASSWORD must contain at least 12 characters.");
        if (password.Length < 12)
            logger.LogWarning("The initial Quiz Bee administrator account is using a weak password. Change it before public deployment.");
        if (await db.Users.AnyAsync(cancellationToken)) return;

        var user = new AppUser { Username = username.Trim(), PasswordHash = "" , Role = "Admin" };
        user.PasswordHash = new PasswordHasher<AppUser>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Created the initial Quiz Bee administrator account {Username}.", user.Username);
    }
}
