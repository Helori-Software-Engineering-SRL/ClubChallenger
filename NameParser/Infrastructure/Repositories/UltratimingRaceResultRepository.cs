using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NameParser.Domain.Entities;
using NameParser.Domain.Repositories;

namespace NameParser.Infrastructure.Repositories
{
	/// <summary>
	/// Reads Ultratiming result pages through their Hydra API. The web page only embeds
	/// the first page of results; the API is used directly so large classifications are complete.
	/// </summary>
	public class UltratimingRaceResultRepository : IRaceResultRepository
	{
		private const int PageSize = 100;
		private static readonly HttpClient HttpClient = CreateHttpClient();

		public static bool IsUltratimingUrl(string input)
		{
			return Uri.TryCreate(input, UriKind.Absolute, out var uri) &&
				string.Equals(uri.Host, "www.ultratiming.live", StringComparison.OrdinalIgnoreCase) &&
				Regex.IsMatch(uri.AbsolutePath, @"/evenement/[^/]+/epreuve/[^/]+", RegexOptions.IgnoreCase);
		}

		public Dictionary<int, string> GetRaceResults(string urlOrFilePath, List<Member> members)
		{
			members ??= new List<Member>();
			if (IsUrl(urlOrFilePath))
				return ParseJsonResults(DownloadResultsJson(urlOrFilePath), members);

			if (!File.Exists(urlOrFilePath))
				throw new FileNotFoundException($"Ultratiming race results file not found: {urlOrFilePath}");

			return ParseJsonResults(File.ReadAllText(urlOrFilePath), members);
		}

		/// <summary>Downloads every result page as one Hydra collection JSON document.</summary>
		public static string DownloadResultsJson(string url)
		{
			var apiBaseUrl = BuildApiUrl(url, 1);
			using var firstDocument = GetJsonDocument(apiBaseUrl);
			var allResults = new List<JsonElement>();
			var totalItems = ReadInt(firstDocument.RootElement, "hydra:totalItems") ?? 0;
			AddMembers(firstDocument.RootElement, allResults);

			var pageCount = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
			for (var page = 2; page <= pageCount; page++)
			{
				using var document = GetJsonDocument(BuildApiUrl(url, page));
				AddMembers(document.RootElement, allResults);
			}

			using var output = new MemoryStream();
			using (var writer = new Utf8JsonWriter(output))
			{
				writer.WriteStartObject();
				writer.WriteNumber("hydra:totalItems", allResults.Count);
				writer.WritePropertyName("hydra:member");
				writer.WriteStartArray();
				foreach (var result in allResults)
					result.WriteTo(writer);
				writer.WriteEndArray();
				writer.WriteEndObject();
			}
			return Encoding.UTF8.GetString(output.ToArray());
		}

		public static Dictionary<int, string> ParseJsonResults(string json, List<Member> members)
		{
			if (string.IsNullOrWhiteSpace(json))
				throw new ArgumentException("Ultratiming results JSON cannot be empty.", nameof(json));

			members ??= new List<Member>();
			using var document = JsonDocument.Parse(json);
			var root = document.RootElement;
			if (!root.TryGetProperty("hydra:member", out var resultArray) || resultArray.ValueKind != JsonValueKind.Array)
				throw new FormatException("The Ultratiming response does not contain a hydra:member result array.");

			var rows = new Dictionary<int, string>
			{
				[1] = "Header;Position;Sex;Bib;Name;Country;Status;Time;Speed;Category;Category Position;"
			};
			var rowId = 2;
			foreach (var result in resultArray.EnumerateArray())
			{
				var row = ConvertResult(result, members);
				if (!string.IsNullOrEmpty(row))
					rows[rowId++] = row;
			}
			return rows;
		}

		private static string ConvertResult(JsonElement result, List<Member> members)
		{
			if (!result.TryGetProperty("user", out var user) || user.ValueKind != JsonValueKind.Object)
				return null;

			var firstName = GetString(user, "firstName");
			var lastName = GetString(user, "lastName");
			if (string.IsNullOrWhiteSpace(firstName) && string.IsNullOrWhiteSpace(lastName))
				return null;

			var member = FindMember(members, firstName, lastName);
			if (member != null)
			{
				firstName = member.FirstName;
				lastName = member.LastName;
			}

			var time = ReadInt(result, "finalTime");
			var rank = ReadInt(result, "rank");
			var genderRank = ReadInt(result, "genderRank");
			var categoryRank = ReadInt(result, "categoryRank");
			var speed = ReadDouble(result, "averageSpeed");
			var sb = new StringBuilder(member == null ? "TWINNER;" : "TMEM;");
			if (time.HasValue && time.Value > 0)
				sb.Append($"RACETIME;{FormatTime(time.Value)};");
			if (rank.HasValue && rank.Value > 0)
				sb.Append($"POS;{rank.Value};");
			if (speed.HasValue && speed.Value > 0)
				sb.Append($"SPEED;{speed.Value.ToString("0.0", CultureInfo.InvariantCulture)};");
			AppendString(sb, "SEX", GetString(result, "gender"));
			if (genderRank.HasValue && genderRank.Value > 0)
				sb.Append($"POSITIONSEX;{genderRank.Value};");
			AppendString(sb, "CATEGORY", GetString(result, "category"));
			if (categoryRank.HasValue && categoryRank.Value > 0)
				sb.Append($"POSITIONCAT;{categoryRank.Value};");
			AppendString(sb, "TEAM", GetString(result, "club"));
			sb.Append($"ISMEMBER;{(member == null ? "0" : "1")};{firstName};{lastName}");
			return sb.ToString();
		}

		private static void AppendString(StringBuilder builder, string key, string value)
		{
			if (!string.IsNullOrWhiteSpace(value))
				builder.Append($"{key};{value};");
		}

		private static Member FindMember(List<Member> members, string firstName, string lastName)
		{
			var normalizedFirst = Normalize(firstName);
			var normalizedLast = Normalize(lastName);
			return members.FirstOrDefault(member =>
				Normalize(member.FirstName) == normalizedFirst && Normalize(member.LastName) == normalizedLast);
		}

		private static string Normalize(string value)
		{
			return value?.NormalizeForComparison() ?? string.Empty;
		}

		private static string BuildApiUrl(string pageUrl, int page)
		{
			if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var uri))
				throw new ArgumentException("Invalid Ultratiming URL.", nameof(pageUrl));

			var match = Regex.Match(uri.AbsolutePath, @"/evenement/(?<event>[^/]+)/epreuve/(?<trial>[^/]+)", RegexOptions.IgnoreCase);
			if (!match.Success)
				throw new ArgumentException("Expected an Ultratiming /evenement/{event}/epreuve/{trial} URL.", nameof(pageUrl));

			return $"https://api.ultratiming.live/events/{match.Groups["event"].Value}/trials/{match.Groups["trial"].Value}/results?itemsPerPage={PageSize}&page={page}";
		}

		private static JsonDocument GetJsonDocument(string url)
		{
			using var response = HttpClient.GetAsync(url).GetAwaiter().GetResult();
			response.EnsureSuccessStatusCode();
			return JsonDocument.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
		}

		private static void AddMembers(JsonElement root, List<JsonElement> target)
		{
			if (root.TryGetProperty("hydra:member", out var members) && members.ValueKind == JsonValueKind.Array)
				foreach (var member in members.EnumerateArray())
					target.Add(member.Clone());
		}

		private static string GetString(JsonElement element, string property)
		{
			return element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
				? value.GetString() ?? string.Empty
				: string.Empty;
		}

		private static int? ReadInt(JsonElement element, string property)
		{
			if (!element.TryGetProperty(property, out var value))
				return null;
			if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
				return number;
			return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed) ? parsed : null;
		}

		private static double? ReadDouble(JsonElement element, string property)
		{
			if (!element.TryGetProperty(property, out var value))
				return null;
			if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
				return number;
			return value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
		}

		private static string FormatTime(int seconds)
		{
			return seconds >= 3600
				? $"{seconds / 3600}:{seconds % 3600 / 60:D2}:{seconds % 60:D2}"
				: $"{seconds / 60}:{seconds % 60:D2}";
		}

		private static bool IsUrl(string input) => Uri.TryCreate(input, UriKind.Absolute, out var uri) &&
			(uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

		private static HttpClient CreateHttpClient()
		{
			var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
			client.DefaultRequestHeaders.UserAgent.ParseAdd("ClubChallenger/1.0");
			client.DefaultRequestHeaders.Accept.ParseAdd("application/ld+json");
			return client;
		}
	}
}