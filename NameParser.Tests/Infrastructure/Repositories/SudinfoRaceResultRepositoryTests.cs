using System.Collections.Generic;
using NameParser.Domain.Entities;
using NameParser.Infrastructure.Repositories;
using Xunit;

namespace NameParser.Tests.Infrastructure.Repositories
{
	public class SudinfoRaceResultRepositoryTests
	{
		[Theory]
		[InlineData("https://challengelameuse.sudinfo.be/classification/2985/", true)]
		[InlineData("https://challengelameuse.sudinfo.be/classement/2985/", false)]
		[InlineData("https://example.com/classification/2985/", false)]
		public void IsSudinfoUrl_RecognizesClassificationPages(string url, bool expected)
		{
			Assert.Equal(expected, SudinfoRaceResultRepository.IsSudinfoUrl(url));
		}

		[Fact]
		public void ParseHtml_ExtractsRunnerDataAndMatchesMember()
		{
			const string html = @"
				<table><tbody>
				<tr class=""category-gen category-S odd"">
					<td><strong><span class=""pos pos-gen"">1</span><span class=""pos pos-S"">1</span></strong></td>
					<td class=""left""><div class=""svg-container sex-h"">Antoine REUL</div></td>
					<td class=""mobile-hide"">8726</td>
					<td>0:20:24</td>
					<td class=""mobile-hide"">19.99</td>
					<td class=""mobile-hide"">3:00</td>
					<td class=""left mobile-hide"">Oupeye Athle - Mj sport</td>
					<td class=""left mobile-hide"">Séniors</td>
					<td class=""mobile-hide"">1</td>
					<td class=""mobile-hide""></td>
				</tr>
				<tr class=""runnerDetail odd""><td colspan=""8"">details</td></tr>
				</tbody></table>";

			var members = new List<Member> { new Member { FirstName = "Antoine", LastName = "REUL" } };
			var results = SudinfoRaceResultRepository.ParseHtml(html, members);

			Assert.Equal(2, results.Count);
			Assert.Contains("TMEM;", results[2]);
			Assert.Contains("RACETIME;20:24;", results[2]);
			Assert.Contains("POS;1;", results[2]);
			Assert.Contains("SPEED;19.99;", results[2]);
			Assert.Contains("CATEGORY;Séniors;", results[2]);
			Assert.Contains("TEAM;Oupeye Athle - Mj sport;", results[2]);
			Assert.EndsWith("Antoine;REUL", results[2]);
		}

		[Fact]
		public void ParseHtml_UsesExternalRunnerWhenNoMemberMatches()
		{
			const string html = @"
				<tr class=""category-gen category-EG odd"">
					<td><span class=""pos pos-gen"">2</span><span class=""pos pos-EG"">1</span></td>
					<td class=""left""><div class=""svg-container sex-f"">François COLLETTE</div></td>
					<td>6014</td><td>0:20:33</td><td>19.85</td><td>3:01</td>
					<td class=""left mobile-hide"">Oupeye Athlétisme</td>
					<td class=""left mobile-hide"">Espoirs Garçons</td><td>1</td><td></td>
				</tr>";

			var results = SudinfoRaceResultRepository.ParseHtml(html, new List<Member>());

			Assert.Contains("TWINNER;", results[2]);
			Assert.Contains("SEX;F;", results[2]);
			Assert.EndsWith("François;COLLETTE", results[2]);
		}
	}
}