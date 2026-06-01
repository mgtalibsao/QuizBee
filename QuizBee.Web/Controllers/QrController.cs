using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QRCoder;
using QuizBee.Web.Services;

namespace QuizBee.Web.Controllers;

[Route("qr")]
[AllowAnonymous]
public sealed class QrController(GuestUrlBuilder guestUrls) : Controller
{
    [HttpGet("join/{pin}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Join(string pin)
    {
        var url = guestUrls.BuildJoinUrl(Request, pin);
        using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        using var code = new PngByteQRCode(data);
        return File(code.GetGraphic(10), "image/png");
    }
}
