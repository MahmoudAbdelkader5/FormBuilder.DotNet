using FormBuilder.Domain.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FormBuilder.API.Controllers
{
    [ApiController]
    [AllowAnonymous]
    [Route("api/docusign-test")]
    public class DocuSignTestController : ControllerBase
    {
        private readonly IDocuSignAuthService _docuSignAuthService;
        private readonly ILogger<DocuSignTestController> _logger;

        public DocuSignTestController(
            IDocuSignAuthService docuSignAuthService,
            ILogger<DocuSignTestController> logger)
        {
            _docuSignAuthService = docuSignAuthService;
            _logger = logger;
        }

        [HttpGet("jwt")]
        public async Task<IActionResult> TestJwtAsync(
            [FromQuery] string? expectedAccountId = null,
            [FromQuery] string? expectedBaseUri = null)
        {
            var authServer = Environment.GetEnvironmentVariable("DS_AUTH_SERVER");
            var integrationKey = Environment.GetEnvironmentVariable("DS_INTEGRATION_KEY");
            var userId = Environment.GetEnvironmentVariable("DS_USER_ID");
            var privateKeyPath = Environment.GetEnvironmentVariable("DS_PRIVATE_KEY_PATH");

            var envCheck = new
            {
                dsAuthServer = authServer,
                dsIntegrationKeyMasked = MaskGuidLikeValue(integrationKey),
                dsUserId = userId,
                dsPrivateKeyPath = privateKeyPath,
                privateKeyFileExists = !string.IsNullOrWhiteSpace(privateKeyPath) && System.IO.File.Exists(privateKeyPath)
            };

            try
            {
                var token = await _docuSignAuthService.GetAccessTokenAsync();
                var account = await _docuSignAuthService.GetAccountInfoAsync(token);

                var accountIdMatches = string.IsNullOrWhiteSpace(expectedAccountId) ||
                                       string.Equals(account.AccountId, expectedAccountId, StringComparison.OrdinalIgnoreCase);

                var normalizedActualBaseUri = NormalizeBaseUri(account.BaseUri);
                var normalizedExpectedBaseUri = NormalizeBaseUri(expectedBaseUri);
                var baseUriMatches = string.IsNullOrWhiteSpace(expectedBaseUri) ||
                                     string.Equals(normalizedActualBaseUri, normalizedExpectedBaseUri, StringComparison.OrdinalIgnoreCase);

                return Ok(new
                {
                    ok = true,
                    jwt = new
                    {
                        accessTokenReceived = !string.IsNullOrWhiteSpace(token),
                        accessTokenLength = token.Length
                    },
                    account = new
                    {
                        accountId = account.AccountId,
                        baseUri = account.BaseUri
                    },
                    expected = new
                    {
                        expectedAccountId,
                        expectedBaseUri,
                        accountIdMatches,
                        baseUriMatches
                    },
                    environment = envCheck
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DocuSign JWT test endpoint failed.");

                return StatusCode(500, new
                {
                    ok = false,
                    error = ex.Message,
                    innerError = ex.InnerException?.Message,
                    environment = envCheck
                });
            }
        }

        private static string? NormalizeBaseUri(string? uri)
        {
            if (string.IsNullOrWhiteSpace(uri))
                return uri;

            return uri.Trim().TrimEnd('/').ToLowerInvariant();
        }

        private static string MaskGuidLikeValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var clean = value.Trim();
            if (clean.Length <= 8)
                return "********";

            return $"{clean[..4]}****{clean[^4..]}";
        }
    }
}
