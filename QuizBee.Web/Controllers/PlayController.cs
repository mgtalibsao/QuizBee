using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuizBee.Web.ViewModels;

namespace QuizBee.Web.Controllers;

[Route("play")]
[AllowAnonymous]
public sealed class PlayController : Controller
{
    [HttpGet("{pin?}")]
    public IActionResult Index(string? pin, string? nickname = null)
        => View(new GuestPlayViewModel { Pin = pin?.Trim() ?? "", Nickname = nickname?.Trim() ?? "" });
}
