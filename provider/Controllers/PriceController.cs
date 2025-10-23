namespace provider.Controllers;
using Microsoft.AspNetCore.Mvc;
[Route("api/[controller]")]
[ApiController]
public class PriceController : ControllerBase
{
    // GET /api/price?symbol=XYZ&date=2025-10-21
    public IActionResult GetPrice([FromQuery] string symbol, [FromQuery] DateTime date)
    {
        var random = new Random();
        var price = Math.Round((decimal)(random.NextDouble() * 100), 2);
        return Ok(new { Symbol = symbol, Date = date, Price = price });
    }
}