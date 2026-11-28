using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using MiotoCarRental.Models.Entities;

namespace MiotoCarRental.Services
{
    public static class ApiBearerDefaults
    {
        public const string AuthenticationScheme = "Bearer";
    }

    public interface IApiTokenService
    {
        string GenerateToken(User user, TimeSpan? lifetime = null);
        ClaimsPrincipal? ValidateToken(string? rawToken, out string? failureReason);
    }

    public class ApiTokenService : IApiTokenService
    {
        private readonly byte[] _secretBytes;
        private readonly string _issuer;
        private readonly TimeSpan _defaultLifetime;

        public ApiTokenService(IConfiguration configuration)
        {
            var secret = configuration["Jwt:SecretKey"];
            if (string.IsNullOrWhiteSpace(secret) || secret.Length < 16)
            {
                secret = "EcoBike_Jwt_HMACSHA256_Default_SecretKey_2026_Secure!";
            }

            _secretBytes = Encoding.UTF8.GetBytes(secret);
            _issuer = configuration["Jwt:Issuer"] ?? "EcoBikePlatform";
            var hours = configuration.GetValue<int>("Jwt:ExpireHours", 24);
            _defaultLifetime = TimeSpan.FromHours(hours > 0 ? hours : 24);
        }

        public string GenerateToken(User user, TimeSpan? lifetime = null)
        {
            var now = DateTimeOffset.UtcNow;
            var exp = now.Add(lifetime ?? _defaultLifetime);

            var headerJson = JsonSerializer.Serialize(new
            {
                alg = "HS256",
                typ = "JWT"
            });

            var payloadJson = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["sub"] = user.Id.ToString(),
                ["email"] = user.Email,
                ["name"] = user.FullName,
                ["role"] = user.Role.ToString(),
                ["iss"] = _issuer,
                ["iat"] = now.ToUnixTimeSeconds(),
                ["exp"] = exp.ToUnixTimeSeconds()
            });

            var headerEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
            var payloadEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
            var unsignedToken = $"{headerEncoded}.{payloadEncoded}";
            var signatureEncoded = ComputeSignature(unsignedToken);

            return $"{unsignedToken}.{signatureEncoded}";
        }

        public ClaimsPrincipal? ValidateToken(string? rawToken, out string? failureReason)
        {
            failureReason = null;

            if (string.IsNullOrWhiteSpace(rawToken))
            {
                failureReason = "Thiếu mã Bearer Token.";
                return null;
            }

            var token = rawToken.Trim();
            if (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                token = token["Bearer ".Length..].Trim();
            }

            var parts = token.Split('.');
            if (parts.Length != 3)
            {
                failureReason = "Định dạng JWT Token không hợp lệ.";
                return null;
            }

            var unsignedToken = $"{parts[0]}.{parts[1]}";
            var expectedSig = ComputeSignature(unsignedToken);

            var providedBytes = Encoding.UTF8.GetBytes(parts[2]);
            var expectedBytes = Encoding.UTF8.GetBytes(expectedSig);

            if (!CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
            {
                failureReason = "Chữ ký Token không hợp lệ hoặc đã bị chỉnh sửa.";
                return null;
            }

            try
            {
                var payloadBytes = Base64UrlDecode(parts[1]);
                using var doc = JsonDocument.Parse(payloadBytes);
                var root = doc.RootElement;

                if (root.TryGetProperty("exp", out var expProp) && expProp.TryGetInt64(out long expUnix))
                {
                    if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expUnix)
                    {
                        failureReason = "Mã Token đã hết hạn sử dụng. Vui lòng tạo Token mới.";
                        return null;
                    }
                }

                var sub = root.TryGetProperty("sub", out var subProp) ? subProp.GetString() ?? "" : "";
                var email = root.TryGetProperty("email", out var emailProp) ? emailProp.GetString() ?? "" : "";
                var name = root.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? "" : "";
                var role = root.TryGetProperty("role", out var roleProp) ? roleProp.GetString() ?? "Renter" : "Renter";

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, sub),
                    new Claim(ClaimTypes.Email, email),
                    new Claim(ClaimTypes.Name, name),
                    new Claim(ClaimTypes.Role, role)
                };

                var identity = new ClaimsIdentity(claims, ApiBearerDefaults.AuthenticationScheme);
                return new ClaimsPrincipal(identity);
            }
            catch
            {
                failureReason = "Không thể giải mã nội dung Token.";
                return null;
            }
        }

        private string ComputeSignature(string unsignedToken)
        {
            using var hmac = new HMACSHA256(_secretBytes);
            var sigBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(unsignedToken));
            return Base64UrlEncode(sigBytes);
        }

        private static string Base64UrlEncode(byte[] data)
        {
            return Convert.ToBase64String(data)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static byte[] Base64UrlDecode(string input)
        {
            var padded = input.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
            }
            return Convert.FromBase64String(padded);
        }
    }

    public class ApiBearerAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly IApiTokenService _tokenService;

        public ApiBearerAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            IApiTokenService tokenService)
            : base(options, logger, encoder)
        {
            _tokenService = tokenService;
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var authHeader = Request.Headers["Authorization"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(authHeader))
            {
                authHeader = Request.Headers["X-Api-Token"].FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(authHeader))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var principal = _tokenService.ValidateToken(authHeader, out var reason);
            if (principal == null)
            {
                Context.Items["ApiAuthFailureReason"] = reason;
                return Task.FromResult(AuthenticateResult.Fail(reason ?? "Invalid Bearer Token"));
            }

            var ticket = new AuthenticationTicket(principal, ApiBearerDefaults.AuthenticationScheme);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            Response.Headers["WWW-Authenticate"] = "Bearer realm=\"EcoBike API\"";
            Response.ContentType = "application/json; charset=utf-8";

            var reason = Context.Items["ApiAuthFailureReason"] as string
                ?? "Yêu cầu nhập mã API Bearer Token! Hãy lấy Token tại POST /api/auth/token rồi bấm nút 'Authorize' (ổ khóa góc phải) để sử dụng.";

            var payload = JsonSerializer.Serialize(new
            {
                status = 401,
                error = "Unauthorized",
                message = reason
            });

            await Response.WriteAsync(payload);
        }

        protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            Response.ContentType = "application/json; charset=utf-8";

            var payload = JsonSerializer.Serialize(new
            {
                status = 403,
                error = "Forbidden",
                message = "Token hiện tại không đủ quyền hạn (yêu cầu quyền Admin) để thực hiện thao tác này."
            });

            await Response.WriteAsync(payload);
        }
    }
}
