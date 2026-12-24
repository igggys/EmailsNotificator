using EmailsNotificator.Api.Auth;
using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Application.Emails;
using EmailsNotificator.Presentation.Emails;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmailsNotificator.Api.Emails;

/// <summary>Email sending and delivery tracking.</summary>
[ApiController]
[Route("api/v1/emails")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemJson)]
public sealed class EmailsController(QueueEmailHandler queueEmail, IEmailQueries queries) : ControllerBase
{
    private const string IdempotencyHeader = "Idempotency-Key";

    // Set per response: [Produces] would also replace the content type of errors.
    private const string Json = "application/json";
    private const string ProblemJson = "application/problem+json";

    /// <summary>Send an email, optionally with files.</summary>
    /// <remarks>A 202 response means the email has been accepted and stored. Check the delivery result at the address in the Location header.</remarks>
    /// <param name="request">The email.</param>
    /// <param name="idempotencyKey">Optional key: repeating a request with it returns the same email and does not create a duplicate.</param>
    /// <param name="cancellationToken"></param>
    [HttpPost]
    [Authorize(AuthScopes.Send)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<EmailAcceptedResponse>(StatusCodes.Status202Accepted, Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemJson)]
    public async Task<IActionResult> Send(
        [FromForm] SendEmailRequest request,
        [FromHeader(Name = IdempotencyHeader)] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var command = await request.ToCommandAsync(User.ClientId, idempotencyKey, cancellationToken);
        var id = await queueEmail.HandleAsync(command, cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id }, new EmailAcceptedResponse(id));
    }

    /// <summary>Email status and attempt history. Only emails created by the same service are available.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(AuthScopes.Read)]
    [ProducesResponseType<EmailResponse>(StatusCodes.Status200OK, Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemJson)]
    public async Task<ActionResult<EmailResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        await queries.GetAsync(id, User.ClientId, cancellationToken) is { } email ? EmailResponse.From(email) : NotFound();
}
