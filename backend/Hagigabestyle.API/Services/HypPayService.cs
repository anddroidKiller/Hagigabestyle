using System.Globalization;
using System.Text;

namespace Hagigabestyle.API.Services;

public class HypPayService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<HypPayService> _logger;

    public HypPayService(HttpClient http, IConfiguration config, ILogger<HypPayService> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    private string BaseUrl => (_config["HypPay:BaseUrl"] ?? "https://pay.hyp.co.il/p/").TrimEnd('/');

    public async Task<string> CreatePaymentPageUrlAsync(
        int orderId,
        decimal amount,
        string customerName,
        string? customerEmail,
        string? customerPhone,
        string? street,
        string? city,
        CancellationToken cancellationToken = default)
    {
        SplitName(customerName, out var firstName, out var lastName);

        var parts = new List<string>
        {
            "action=APISign",
            "What=SIGN",
            "Sign=True",
            "UTF8=True",
            "UTF8out=True",
            $"Masof={Escape(_config["HypPay:Masof"])}",
            $"KEY={Escape(_config["HypPay:Key"])}",
            $"PassP={Escape(_config["HypPay:PassP"])}",
            $"Amount={Escape(amount.ToString("0.##", CultureInfo.InvariantCulture))}",
            "Coin=1",
            $"Order={orderId}",
            $"PageLang={Escape(_config["HypPay:PageLang"] ?? "HEB")}",
        };

        if (!string.IsNullOrWhiteSpace(firstName))
            parts.Add($"ClientName={Escape(firstName)}");
        if (!string.IsNullOrWhiteSpace(lastName))
            parts.Add($"ClientLName={Escape(lastName)}");
        if (!string.IsNullOrWhiteSpace(customerEmail))
            parts.Add($"email={Escape(customerEmail)}");
        if (!string.IsNullOrWhiteSpace(customerPhone))
            parts.Add($"cell={Escape(customerPhone)}");
        if (!string.IsNullOrWhiteSpace(street))
            parts.Add($"street={Escape(street)}");
        if (!string.IsNullOrWhiteSpace(city))
            parts.Add($"city={Escape(city)}");

        var signUrl = $"{BaseUrl}/?{string.Join("&", parts)}";
        _logger.LogDebug("Hyp APISign request for order {OrderId}", orderId);

        var response = await ReadHypResponseAsync(signUrl, cancellationToken);

        if (response.StartsWith("<", StringComparison.Ordinal))
        {
            _logger.LogError("Hyp APISign returned HTML for order {OrderId}", orderId);
            throw new InvalidOperationException("Hyp Pay returned an unexpected error page.");
        }

        var parsed = ParseQueryString(response);
        if (parsed.TryGetValue("CCode", out var ccode) && ccode != "0")
        {
            _logger.LogError("Hyp APISign failed for order {OrderId}: CCode={CCode}", orderId, ccode);
            throw new InvalidOperationException($"Hyp Pay signing failed (CCode={ccode}).");
        }

        return $"{BaseUrl}/?{response}";
    }

    /// <summary>
    /// Verifies the query string Hyp appends when redirecting to the merchant success URL.
    /// Parameter order must match the redirect exactly.
    /// </summary>
    public async Task<bool> VerifyPaymentRedirectAsync(string redirectQuery, CancellationToken cancellationToken = default)
    {
        redirectQuery = redirectQuery.Trim().TrimStart('?');
        if (string.IsNullOrEmpty(redirectQuery))
            return false;

        var verifyQs =
            $"action=APISign&What=VERIFY&Masof={Escape(_config["HypPay:Masof"])}&KEY={Escape(_config["HypPay:Key"])}&PassP={Escape(_config["HypPay:PassP"])}&{redirectQuery}";

        var verifyUrl = $"{BaseUrl}/?{verifyQs}";
        var response = await ReadHypResponseAsync(verifyUrl, cancellationToken);

        if (response.StartsWith("<", StringComparison.Ordinal))
        {
            _logger.LogWarning("Hyp VERIFY returned HTML");
            return false;
        }

        var parsed = ParseQueryString(response);
        var ok = parsed.GetValueOrDefault("CCode") == "0";
        _logger.LogInformation("Hyp VERIFY result: CCode={CCode}, Success={Success}",
            parsed.GetValueOrDefault("CCode"), ok);
        return ok;
    }

    public static Dictionary<string, string> ParseQueryString(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        query = query.Trim().TrimStart('?');
        if (string.IsNullOrEmpty(query))
            return result;

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            if (eq < 0)
            {
                result[UrlDecode(pair)] = "";
                continue;
            }

            var key = UrlDecode(pair[..eq]);
            var value = UrlDecode(pair[(eq + 1)..]);
            result[key] = value;
        }

        return result;
    }

    private async Task<string> ReadHypResponseAsync(string url, CancellationToken cancellationToken)
    {
        var bytes = await _http.GetByteArrayAsync(url, cancellationToken);
        return Encoding.UTF8.GetString(bytes).Trim();
    }

    private static string Escape(string? value) => Uri.EscapeDataString(value ?? "");

    private static string UrlDecode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));

    private static void SplitName(string fullName, out string firstName, out string lastName)
    {
        var trimmed = fullName.Trim();
        var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        firstName = parts.Length > 0 ? parts[0] : trimmed;
        lastName = parts.Length > 1 ? parts[1] : "";
    }
}