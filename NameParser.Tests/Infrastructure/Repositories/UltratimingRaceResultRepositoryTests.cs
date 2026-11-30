using System.Collections.Generic;
using NameParser.Domain.Entities;
using NameParser.Infrastructure.Repositories;
using Xunit;

namespace NameParser.Tests.Infrastructure.Repositories
{
	public class UltratimingRaceResultRepositoryTests
	{
		[Theory]
		[InlineData("https://www.ultratiming.live/evenement/course/epreuve/10km/resultats", true)]
		[InlineData("https://www.ultratiming.live/en/evenement/course/epreuve/corrida-8km/resultats#epreuves", true)]
		[InlineData("https://example.com/evenement/course/epreuve/10km/resultats", false)]
		public void IsUltratimingUrl_RecognizesResultAndInfoUrls(string url, bool expected)
		{
			Assert.Equal(expected, UltratimingRaceResultRepository.IsUltratimingUrl(url));
		}

		[Fact]
		public void ParseJsonResults_MapsRanksTimeAndMember()
		{
			var json = @"{
			  ""hydra:member"": [
				{
				  ""user"": { ""firstName"": ""Jean"", ""lastName"": ""DUPONT"" },
				  ""gender"": ""M"", ""genderRank"": 4, ""raceNumber"": ""42"",
				  ""category"": ""SeH"", ""categoryRank"": 2, ""club"": ""Club Challenger"",
				  ""rank"": 7, ""finalTime"": 3661, ""averageSpeed"": 10.4
				},
				{
				  ""user"": { ""firstName"": ""Marie"", ""lastName"": ""MARTIN"" },
				  ""gender"": ""F"", ""genderRank"": 1, ""rank"": 8, ""finalTime"": 2519
				}
			  ]
			}";

			var members = new List<Member> { new Member { FirstName = "Jean", LastName = "Dupont" } };
			var results = UltratimingRaceResultRepository.ParseJsonResults(json, members);

			Assert.Equal(3, results.Count);
			Assert.Contains("TMEM;", results[2]);
			Assert.Contains("RACETIME;1:01:01;", results[2]);
			Assert.Contains("POS;7;", results[2]);
			Assert.Contains("POSITIONSEX;4;", results[2]);
			Assert.Contains("POSITIONCAT;2;", results[2]);
			Assert.EndsWith("Jean;Dupont", results[2]);
			Assert.StartsWith("TWINNER;", results[3]);
			Assert.Contains("RACETIME;41:59;", results[3]);
		}
	}
}