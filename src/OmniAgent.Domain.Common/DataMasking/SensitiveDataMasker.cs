using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OmniAgent.DataMasking;

public static partial class SensitiveDataMasker
{
    public const string Secret = "secret";
    public const string Card = "card";
    public const string Iban = "iban";
    public const string NationalId = "nationalid";
    public const string Email = "email";

    public static readonly IReadOnlyList<string> DefaultCategories = [Secret, Card, Iban, NationalId];

    private static readonly (string Category, Regex Pattern, Func<Match, bool> IsMatch)[] Rules =
    [
        (Secret, PrivateKeyRegex(), _ => true),
        (Secret, ApiKeyRegex(), _ => true),
        (Secret, JwtRegex(), _ => true),
        (Secret, PasswordRegex(), _ => true),
        (Iban, IbanRegex(), match => IsValidIban(match.Value)),
        (Card, CardRegex(), match => IsValidCardNumber(match.Value)),
        (NationalId, NationalIdRegex(), match => IsValidTurkishId(match.Value)),
        (Email, EmailRegex(), _ => true)
    ];

    public static string? MaskDefault(string? text) =>
        string.IsNullOrEmpty(text) ? text : Mask(text, DefaultCategories);

    public static string Mask(string text, IReadOnlyCollection<string> categories)
    {
        foreach (var (category, pattern, isMatch) in Rules)
        {
            if (!categories.Contains(category, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            text = pattern.Replace(text, match => isMatch(match) ? $"[REDACTED:{category}]" : match.Value);
        }

        return text;
    }

    private static bool IsValidCardNumber(string value)
    {
        var digits = value.Where(char.IsAsciiDigit).Select(x => x - '0').Reverse().ToArray();

        // Luhn check.
        return digits.Length is >= 13 and <= 19
               && digits.Any(x => x != 0)
               && digits.Select((digit, i) => i % 2 == 0 ? digit : digit * 2 > 9 ? digit * 2 - 9 : digit * 2).Sum() % 10 == 0;
    }

    private static bool IsValidIban(string value)
    {
        var compact = value.Replace(" ", string.Empty);

        if (compact.Length is < 15 or > 34)
        {
            return false;
        }

        var remainder = 0;

        foreach (var character in compact[4..] + compact[..4])
        {
            var number = char.IsAsciiDigit(character) ? character - '0' : character - 'A' + 10;
            remainder = (remainder * (number > 9 ? 100 : 10) + number) % 97;
        }

        return remainder == 1;
    }

    private static bool IsValidTurkishId(string value)
    {
        var digits = value.Select(x => x - '0').ToArray();
        var odd = digits[0] + digits[2] + digits[4] + digits[6] + digits[8];
        var even = digits[1] + digits[3] + digits[5] + digits[7];

        return ((odd * 7 - even) % 10 + 10) % 10 == digits[9]
               && digits.Take(10).Sum() % 10 == digits[10];
    }

    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?-----END [A-Z ]*PRIVATE KEY-----")]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"\b(?:sk-[A-Za-z0-9_\-]{20,}|AIza[0-9A-Za-z_\-]{35}|gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{22,}|xox[abprs]-[A-Za-z0-9\-]{10,}|AKIA[0-9A-Z]{16})(?![A-Za-z0-9])")]
    private static partial Regex ApiKeyRegex();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}\.[A-Za-z0-9_\-]{8,}")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"(?<=\b(?:password|pwd)\s*=\s*)[^;\s""']+", RegexOptions.IgnoreCase)]
    private static partial Regex PasswordRegex();

    [GeneratedRegex(@"\b[A-Z]{2}\d{2}(?: ?[A-Z0-9]{4}){2,7}(?: ?[A-Z0-9]{1,3})?\b")]
    private static partial Regex IbanRegex();

    [GeneratedRegex(@"(?<![\w.])\d(?:[ \-]?\d){12,18}(?![\w.])")]
    private static partial Regex CardRegex();

    [GeneratedRegex(@"(?<![\w.])[1-9]\d{10}(?![\w.])")]
    private static partial Regex NationalIdRegex();

    [GeneratedRegex(@"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b")]
    private static partial Regex EmailRegex();
}