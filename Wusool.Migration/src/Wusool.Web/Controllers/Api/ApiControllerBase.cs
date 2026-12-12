using Microsoft.AspNetCore.Mvc;

namespace Wusool.Web.Controllers.Api;

// API controllers use explicit /api routes, independently of MVC view routes.
[ApiController]
[Route("api/[controller]")]
public abstract class ApiControllerBase : ControllerBase;
