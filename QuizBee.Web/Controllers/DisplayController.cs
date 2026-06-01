using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuizBee.Web.Services;
using QuizBee.Web.ViewModels;

namespace QuizBee.Web.Controllers;

[Route("display")]
[AllowAnonymous]
public sealed class DisplayController(IGameService games, GuestUrlBuilder guestUrls) : Controller
{
    [HttpGet("{pin}")]
    public async Task<IActionResult> Index(string pin)
    {
        try
        {
            var snapshot = await games.GetSnapshotAsync(pin, SnapshotAudience.Display);
            return View(new DisplayViewModel
            {
                Pin = pin,
                QuizTitle = snapshot.QuizTitle,
                JoinUrl = guestUrls.BuildJoinUrl(Request, pin)
            });
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }
}
