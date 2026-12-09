using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SignalRx.Infrastructure.Accounts;

namespace SignalRx.Api.Controllers;

public record DemoResponse(string Email, string Password);

[ApiController]
[Route("api/demo")]
public class DemoController(IHostEnvironment environment) : ControllerBase
{
    /// <summary>Lets the login page offer the demo account. Not found outside Development.</summary>
    [AllowAnonymous]
    [HttpGet]
    public ActionResult<DemoResponse> Get() =>
        environment.IsDevelopment() ? new DemoResponse(DemoAccounts.Email, DemoAccounts.Password) : NotFound();
}
