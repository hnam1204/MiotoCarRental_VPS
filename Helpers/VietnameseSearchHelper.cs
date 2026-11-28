using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MiotoCarRental.Models.Entities;

namespace MiotoCarRental.Helpers
{
    public static class VietnameseSearchHelper
    {
        private static readonly string[] StudentIntentPhrases =
        {
            "hoc sinh",
            "sinh vien",
            "nu sinh",
            "hssv",
            "hs sv",
            "cap 3",
            "mien bang",
            "mien a1",
            "khong can bang",
            "khong bang",
            "chua co bang",
            "duoi 50",
            "50cc",
            "pho thong"
        };

        private static readonly string[] StudentStripTokens =
        {
            "xe may dien",
            "xe dien",
            "xe may",
            "cho hoc sinh",
            "danh cho",
            "hoc sinh",
            "sinh vien",
            "nu sinh",
            "hssv",
            "cap 3",
            "mien bang lai a1",
            "mien bang a1",
            "mien bang lai",
            "mien bang",
            "mien a1",
            "khong can bang lai a1",
            "khong can bang a1",
            "khong can bang",
            "khong bang lai",
            "khong bang",
            "chua co bang",
            "duoi 50km/h",
            "duoi 50km",
            "duoi 50",
            "50cc",
            "pho thong"
        };

        public static string Normalize(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var replaced = input
                .Replace('đ', 'd')
                .Replace('Đ', 'd')
                .Normalize(NormalizationForm.FormD);

            var sb = new StringBuilder(replaced.Length);
            foreach (var ch in replaced)
            {
                var uc = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (uc != UnicodeCategory.NonSpacingMark)
                {
                    if (char.IsLetterOrDigit(ch) || ch == '+')
                        sb.Append(char.ToLowerInvariant(ch));
                    else
                        sb.Append(' ');
                }
            }

            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        public static bool IsStudentIntent(string? rawKeyword)
        {
            var norm = Normalize(rawKeyword);
            if (string.IsNullOrEmpty(norm))
                return false;

            foreach (var phrase in StudentIntentPhrases)
            {
                if (ContainsPhrase(norm, phrase))
                    return true;
            }

            var tokens = norm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return tokens.Contains("sv") || tokens.Contains("hs");
        }

        public static bool MatchesText(string? fieldValue, string? searchValue)
        {
            if (string.IsNullOrWhiteSpace(searchValue))
                return true;
            if (string.IsNullOrWhiteSpace(fieldValue))
                return false;

            var normField = Normalize(fieldValue);
            var normSearch = Normalize(searchValue);
            return ContainsPhrase(normField, normSearch);
        }

        public static bool MatchesVehicle(Vehicle v, string? rawKeyword)
        {
            if (string.IsNullOrWhiteSpace(rawKeyword))
                return true;

            var normKw = Normalize(rawKeyword);
            if (string.IsNullOrEmpty(normKw))
                return true;

            var rawCombined = string.Join(" | ",
                v.Brand ?? "",
                v.Model ?? "",
                v.Description ?? "",
                v.City ?? "",
                v.District ?? "",
                v.Address ?? "",
                v.BatteryType ?? "",
                v.FeaturesJson ?? "");

            var normFields = Normalize(rawCombined);

            // 1. Khớp trực tiếp cụm từ đã bỏ dấu (hỗ trợ cả có dấu & không dấu: "quan 1", "da nang", "quantum", "evo200"...)
            if (ContainsPhrase(normFields, normKw))
                return true;

            // 2. Nhận diện thông minh ý định tìm xe Học sinh / Sinh viên / Miễn bằng A1
            if (IsStudentIntent(rawKeyword))
            {
                bool isStudentBike = v.Category == VehicleCategory.Economy || !v.RequiresLicenseA1;
                if (!isStudentBike)
                    return false;

                // Kiểm tra xem người dùng có gõ kèm tên hãng hoặc thành phố không (VD: "vinfast hoc sinh", "hoc sinh ha noi")
                var remainder = " " + normKw + " ";
                foreach (var strip in StudentStripTokens)
                {
                    remainder = remainder.Replace(" " + strip + " ", " ", StringComparison.Ordinal);
                }

                var remainingTokens = remainder
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(t => t != "xe" && t != "sv" && t != "hs" && t != "a1" && t != "lai")
                    .ToArray();

                if (remainingTokens.Length == 0)
                    return true;

                var remainderPhrase = string.Join(" ", remainingTokens);
                return ContainsPhrase(normFields, remainderPhrase)
                    || remainingTokens.All(tok => ContainsPhrase(normFields, tok));
            }

            return false;
        }

        private static bool ContainsPhrase(string normalizedHaystack, string normalizedNeedle)
        {
            if (string.IsNullOrEmpty(normalizedNeedle))
                return true;
            if (string.IsNullOrEmpty(normalizedHaystack))
                return false;

            // Nếu từ khóa kết thúc bằng khoảng trắng + chữ số (VD: "quan 1"), kiểm tra ranh giới từ để không khớp nhầm "quan 10"
            if (Regex.IsMatch(normalizedNeedle, @"(^|\s)\d+$"))
            {
                return Regex.IsMatch(normalizedHaystack, $@"(^|\s){Regex.Escape(normalizedNeedle)}(\s|$)");
            }

            return normalizedHaystack.Contains(normalizedNeedle, StringComparison.Ordinal);
        }
    }
}
