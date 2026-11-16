using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using NameParser.Domain.Entities;
using NameParser.Domain.Repositories;

namespace NameParser.Infrastructure.Repositories
{
	/// <summary>
	/// Reads classification pages published by Challenge La Meuse / Sudinfo.
	/// </summary>
	public class SudinfoRaceResultRepository : IRaceResultRepository
	{
		private static readonly HttpClient HttpClient = CreateHttpClient();
		private static readonly Regex RunnerRowRegex = new Regex(
			@"<tr\b[^>]*class\s*=\s*[""'][^""']*\bcategory-gen\b[^""']*[""'][^>]*>(?<row>.*?)</tr>",
			RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
		private static readonly Regex CellRegex = new Regex(
			@"<td\b[^>]*>(?<cell>.*?)</td>",
			RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
		private static readonly Regex GeneralPositionRegex = new Regex(
			@"<span\b[^>]*class\s*=\s*[""'][^""']*\bpos-gen\b[^""']*[""'][^>]*>(?<value>.*?)</span>",
			RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

		static SudinfoRaceResultRepository()
		{
			HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
			HttpClient.DefaultRequestHeaders.Accept.ParseAdd("text/html, application/xhtml+xml");
			HttpClient.Timeout = TimeSpan.FromSeconds(30);
		}

		public static bool IsSudinfoUrl(string input)
		{
			if (!Uri.TryCreate(input, UriKind.Absolute, out var uri) ||
				(uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
			{
				return false;
			}

			return (string.Equals(uri.Host, "challengelameuse.sudinfo.be", StringComparison.OrdinalIgnoreCase) ||
					string.Equals(uri.Host, "www.challengelameuse.sudinfo.be", StringComparison.OrdinalIgnoreCase)) &&
				   uri.AbsolutePath.IndexOf("/classification/", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		public static string DownloadHtml(string url)
		{
			if (!IsSudinfoUrl(url))
				throw new ArgumentException("The URL is not a Challenge La Meuse classification URL.", nameof(url));

			return HttpClient.GetStringAsync(url).GetAwaiter().GetResult();
		}

		public Dictionary<int, string> GetRaceResults(string urlOrFilePath, List<Member> members)
		{
			if (string.IsNullOrWhiteSpace(urlOrFilePath))
				throw new ArgumentException("A Sudinfo classification URL or HTML file is required.", nameof(urlOrFilePath));

			var html = IsSudinfoUrl(urlOrFilePath)
				? DownloadHtml(urlOrFilePath)
				: File.ReadAllText(urlOrFilePath);

			return ParseHtml(html, members ?? new List<Member>());
		}

		public static Dictionary<int, string> ParseHtml(string html, List<Member> members)
		{
			if (string.IsNullOrWhiteSpace(html))
				throw new ArgumentException("Classification HTML cannot be empty.", nameof(html));

			var results = new Dictionary<int, string>
			{
				[1] = "Header;Position;Name;Bib;Time;Speed;Pace;Club;Category;Category Position;Challenge Bib;Sex;"
			};

			int rowId = 2;
			foreach (Match rowMatch in RunnerRowRegex.Matches(html))
			{
				var cells = CellRegex.Matches(rowMatch.Groups["row"].Value)
					.Cast<Match>()
					.Select(match => CleanText(match.Groups["cell"].Value))
					.ToList();

				if (cells.Count < 9)
					continue;

				var positionMatch = GeneralPositionRegex.Match(rowMatch.Groups["row"].Value);
				var positionText = CleanText(positionMatch.Success ? positionMatch.Groups["value"].Value : cells[0]);
				var positionNumber = Regex.Match(positionText, @"\d+");
				if (!int.TryParse(positionNumber.Success ? positionNumber.Value : positionText, out var position) ||
					!TryParseTime(cells[3], out var raceTime))
				{
					continue;
				}

				var (firstName, lastName) = SplitName(cells[1]);
				var matchedMember = FindMatchingMember(members, firstName, lastName, cells[1]);
				var isMember = matchedMember != null;
				if (matchedMember != null)
				{
					firstName = matchedMember.FirstName;
					lastName = matchedMember.LastName;
				}

				var builder = new StringBuilder(isMember ? "TMEM;" : "TWINNER;");
				builder.Append($"RACETIME;{FormatTime(raceTime)};POS;{position};");

				if (double.TryParse(cells[4].Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var speed))
					builder.Append($"SPEED;{speed.ToString("0.##", CultureInfo.InvariantCulture)};");

				var sex = rowMatch.Groups["row"].Value.IndexOf("sex-f", StringComparison.OrdinalIgnoreCase) >= 0 ? "F" :
						  rowMatch.Groups["row"].Value.IndexOf("sex-h", StringComparison.OrdinalIgnoreCase) >= 0 ? "M" : null;
				if (!string.IsNullOrWhiteSpace(sex))
					builder.Append($"SEX;{sex};");

				if (!string.IsNullOrWhiteSpace(cells[7]))
					builder.Append($"CATEGORY;{cells[7]};");
				if (int.TryParse(cells[8], out var categoryPosition) && categoryPosition > 0)
					builder.Append($"POSITIONCAT;{categoryPosition};");
				if (!string.IsNullOrWhiteSpace(cells[6]))
					builder.Append($"TEAM;{cells[6]};");

				builder.Append($"ISMEMBER;{(isMember ? "1" : "0")};{firstName};{lastName}");
				results[rowId++] = builder.ToString();
			}

			return results;
		}

		private static HttpClient CreateHttpClient() => new HttpClient();

		private static string CleanText(string value)
		{
			var withoutTags = Regex.Replace(value, @"<[^>]+>", " ");
			return WebUtility.HtmlDecode(Regex.Replace(withoutTags, @"\s+", " ")).Trim();
		}

		private static (string firstName, string lastName) SplitName(string fullName)
		{
			var tokens = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (tokens.Length < 2)
				return (fullName, "Participant");

			return (string.Join(" ", tokens.Take(tokens.Length - 1)), tokens[tokens.Length - 1]);
		}

		private static Member FindMatchingMember(List<Member> members, string firstName, string lastName, string fullName)
		{
			var normalizedFullName = Normalize(fullName);
			return members.FirstOrDefault(member =>
				Normalize($"{member.FirstName} {member.LastName}") == normalizedFullName ||
				(Normalize(member.FirstName) == Normalize(firstName) && Normalize(member.LastName) == Normalize(lastName)));
		}

		private static string Normalize(string value) =>
			Regex.Replace(value ?? string.Empty, @"[^\p{L}\p{N}]", string.Empty).ToUpperInvariant();

		private static bool TryParseTime(string value, out TimeSpan time)
		{
			return TimeSpan.TryParseExact(value, new[] { @"h\:mm\:ss", @"hh\:mm\:ss", @"m\:ss", @"mm\:ss" },
					   CultureInfo.InvariantCulture, out time) ||
				   TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out time);
		}

		private static string FormatTime(TimeSpan time) => time.TotalHours >= 1
			? time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
			: time.ToString(@"m\:ss", CultureInfo.InvariantCulture);
	}
}