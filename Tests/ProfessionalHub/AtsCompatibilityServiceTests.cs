using ProfessionalHub.Models;
using ProfessionalHub.Services;
using Xunit;

namespace ProfessionalHub.Import.Tests;

public sealed class AtsCompatibilityServiceTests
{
    [Fact]
    public void RecognizesCommonExpandedResumeSectionHeadings()
    {
        const string text = """
            PROFESSIONAL SUMMARY: Senior software engineer with extensive experience designing and delivering
            enterprise applications, cloud services, APIs and database solutions for business teams.

            EMPLOYMENT HISTORY
            Senior Software Engineer | Example Technologies | Jan 2020 - Present
            Designed and delivered cloud services, improved API performance, automated deployments and
            supported production applications used by multiple business teams.

            TECHNICAL SKILLS
            C#, .NET, ASP.NET Core, Azure, SQL, REST APIs, microservices and Git.

            ACADEMIC QUALIFICATIONS
            Bachelor of Commerce, Noble Degree College, Osmania University, 1997.
            """;

        var result = Analyze(text);

        AssertSection(result, "Professional summary");
        AssertSection(result, "Work experience");
        AssertSection(result, "Skills section");
        AssertSection(result, "Education section");
    }

    [Fact]
    public void RecognizesStandaloneHeadingsAndContentOnFollowingLines()
    {
        const string text = """
            Career Summary
            Software engineer with experience building enterprise applications and delivering reliable
            services for customers across multiple business domains.

            Professional Experience
            Software Engineer | Example Company | 2021 - Present
            Developed and maintained customer-facing services, improved application performance, delivered
            new business features, automated routine deployment activities and resolved production issues.

            Educational Background
            Bachelor of Commerce, Example College, 1997.
            """;

        var result = Analyze(text);

        AssertSection(result, "Professional summary");
        AssertSection(result, "Work experience");
        AssertSection(result, "Education section");
    }

    [Fact]
    public void DoesNotCountSectionWordsMentionedOnlyInsideOrdinaryParagraphs()
    {
        const string text = """
            My professional summary describes my work experience, skills and education in detail.
            I have experience developing applications and supporting business teams.
            """;

        var result = Analyze(text);

        Assert.Equal(0, result.Checks.Single(x => x.Name == "Professional summary").Score);
        Assert.Equal(0, result.Checks.Single(x => x.Name == "Work experience").Score);
        Assert.Equal(0, result.Checks.Single(x => x.Name == "Education section").Score);
    }

    [Fact]
    public void DoesNotGiveFullCreditToAnEmptySectionHeading()
    {
        const string text = """
            Professional Summary

            Work Experience

            Education
            """;

        var result = Analyze(text);

        Assert.True(result.Checks.Single(x => x.Name == "Professional summary").Score < 100);
        Assert.True(result.Checks.Single(x => x.Name == "Work experience").Score < 100);
        Assert.True(result.Checks.Single(x => x.Name == "Education section").Score < 100);
    }

    private static AtsResult Analyze(string text)
    {
        var resume = new ParsedResume(text, "PDF", "resume.pdf", [], 1024, 2, 11, 10);
        return new AtsCompatibilityService().Analyze(resume);
    }

    private static void AssertSection(AtsResult result, string name)
    {
        var check = result.Checks.Single(x => x.Name == name);
        Assert.Equal(100, check.Score);
    }
}