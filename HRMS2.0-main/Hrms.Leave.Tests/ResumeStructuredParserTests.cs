using System.IO.Compression;
using System.Text;
using Hrms.Models.Recruitment;
using Hrms.Services.Implementation.Recruitment;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hrms.Leave.Tests;

public class ResumeStructuredParserTests
{
    const string SampleResume = """
        Pavithra C
        pavithra.c@email.com | +91 98765 43210
        Location: Chennai, Tamil Nadu, India 600001
        DOB: 15 Mar 1998
        Gender: Male

        Work Experience
        Senior Data Analyst at Aetram Infotech | Jan 2023 - Present
        - Built automated financial dashboards in Power BI
        - Led SQL data modeling initiatives
        Data Analyst at FinCore Labs | Jun 2020 - Dec 2022
        - Automated monthly reporting pipelines

        Education
        B.Tech Computer Science - Anna University | 2016 - 2020
        CGPA: 8.6

        Skills
        SQL, Power BI, Python, Excel, Tableau

        Languages
        English (Fluent), Tamil (Native)

        Certifications
        Microsoft Certified: Power BI Data Analyst Associate
        """;

    [Fact]
    public void Parses_personal_work_education_skills_languages_and_certifications()
    {
        var result = ResumeStructuredParser.Parse(SampleResume);

        Assert.Equal("Succeeded", result.Summary.Status);
        Assert.Equal("Pavithra", result.Personal.FirstName);
        Assert.Equal("C", result.Personal.LastName);
        Assert.Equal("+91", result.Personal.CountryCode);
        Assert.Equal("98765 43210", result.Personal.Phone);
        Assert.Equal("1998-03-15", result.Personal.DateOfBirth);
        Assert.Equal("Male", result.Personal.Gender);
        Assert.Equal("Chennai", result.Personal.City);
        Assert.Equal("Tamil Nadu", result.Personal.State);
        Assert.Equal("India", result.Personal.Country);
        Assert.Equal("600001", result.Personal.PostalCode);

        Assert.Equal(2, result.Work.Count);
        Assert.Equal("Senior Data Analyst", result.Work[0].JobTitle);
        Assert.Equal("Aetram Infotech", result.Work[0].Company);
        Assert.True(result.Work[0].CurrentlyWorking);
        Assert.Equal("Data Analyst", result.Work[1].JobTitle);
        Assert.Equal("FinCore Labs", result.Work[1].Company);
        Assert.False(result.Work[1].CurrentlyWorking);

        Assert.Single(result.Education);
        Assert.Equal("B.Tech Computer Science", result.Education[0].Degree);
        Assert.Equal("Anna University", result.Education[0].Institution);
        Assert.Equal("CGPA: 8.6", result.Education[0].Grade);

        Assert.Contains("SQL", result.Skills);
        Assert.Contains("Power BI", result.Skills);
        Assert.Contains("Python", result.Skills);

        Assert.Equal(2, result.Languages.Count);
        Assert.Single(result.Certifications);
    }

    [Fact]
    public void Parses_company_first_layout_core_skills_bullets_and_project_sections()
    {
        const string resume = """
            DHARSHAN CHINNARAJ
            Senior Software Developer
            Tamil Nadu, India | +91 97906 12143 | pavithrachinnaraj@gmail.com

            PROFESSIONAL SUMMARY
            Senior Software Engineer with 10+ years of experience.

            CORE SKILLS
            Languages: C#, Java, JavaScript, SQL
            Frontend: React.js, HTML5, CSS3

            PROFESSIONAL EXPERIENCE
            Newgen Digital — Senior Software Engineer Dec 2022 – 2026
            ● Design and develop enterprise applications using .NET and React.js.
            ● Manage CI/CD deployments using Jenkins and Azure DevOps.
            Virran Tech — Software Engineer 2018 – 2020
            ● Developed and maintained RESTful APIs using ASP.NET Core.

            PROJECT EXPERIENCE
            Air Suvidha 2.0 — Full Stack Developer
            ● Built a production multi-app microservices platform.

            EDUCATION
            Bachelor of Engineering (B.E.) in Computer Science and Engineering — Arunai College of Engineering, Anna University — 2013
            """;

        var result = ResumeStructuredParser.Parse(resume);

        Assert.Equal("DHARSHAN", result.Personal.FirstName);
        Assert.Equal("Tamil Nadu", result.Personal.State);
        Assert.Equal("India", result.Personal.Country);

        Assert.Equal(2, result.Work.Count);
        Assert.Equal("Senior Software Engineer", result.Work[0].JobTitle);
        Assert.Equal("Newgen Digital", result.Work[0].Company);
        Assert.Equal("Design and develop enterprise applications using .NET and React.js.", result.Work[0].Description?.Split('\n').First());
        Assert.Equal("Software Engineer", result.Work[1].JobTitle);
        Assert.Equal("Virran Tech", result.Work[1].Company);
        Assert.DoesNotContain(result.Work, w => w.JobTitle == "Full Stack Developer");

        Assert.Contains("C#", result.Skills);
        Assert.Contains("React.js", result.Skills);

        Assert.Single(result.Education);
        Assert.Equal("Bachelor of Engineering (B.E.) in Computer Science and Engineering", result.Education[0].Degree);
        Assert.Equal("Arunai College of Engineering, Anna University", result.Education[0].Institution);
        Assert.Equal("2013-06-01", result.Education[0].EndDate);
    }

    [Fact]
    public void ApplyToForm_does_not_overwrite_manually_entered_candidate_values()
    {
        var extracted = ResumeStructuredParser.Parse(SampleResume);
        var form = new ReferralApplicationForm
        {
            GivenName = "Pavithra",
            Phone = "9999900000"
        };

        var filled = ResumeStructuredParser.ApplyToForm(form, extracted);

        Assert.Equal("Pavithra", form.GivenName);
        Assert.Equal("9999900000", form.Phone);
        Assert.Equal("C", form.FamilyName);
        Assert.Equal("Chennai", form.City);
        Assert.Equal(2, form.Work.Count);
        Assert.DoesNotContain("givenName", filled);
        Assert.DoesNotContain("phone", filled);
        Assert.Contains("city", filled);
        Assert.Contains("work", filled);
    }

    [Fact]
    public void Empty_resume_returns_graceful_fallback()
    {
        var result = ResumeStructuredParser.Parse("   ");
        Assert.Equal("Failed", result.Summary.Status);
        Assert.Contains("couldn't automatically extract", result.Summary.Message);
    }

    [Fact]
    public async Task DocumentResumeTextExtractor_reads_docx_paragraphs()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("word/document.xml");
            await using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            await writer.WriteAsync("""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:body>
                    <w:p><w:r><w:t>Pavithra C</w:t></w:r></w:p>
                    <w:p><w:r><w:t>Skills</w:t></w:r></w:p>
                    <w:p><w:r><w:t>SQL, Power BI, Excel</w:t></w:r></w:p>
                  </w:body>
                </w:document>
                """);
        }
        ms.Position = 0;

        var extractor = new DocumentResumeTextExtractor(NullLogger<DocumentResumeTextExtractor>.Instance);
        Assert.True(extractor.IsAvailable);

        var text = await extractor.ExtractAsync(ms, "Pavithra_Resume.docx", CancellationToken.None);
        Assert.NotNull(text);
        Assert.Contains("Pavithra C", text);
        Assert.Contains("Power BI", text);
    }

    [Fact]
    public async Task DocumentResumeTextExtractor_reads_pdf_text()
    {
        using var ms = new MemoryStream();
        var document = new iTextSharp.text.Document();
        iTextSharp.text.pdf.PdfWriter.GetInstance(document, ms);
        document.Open();
        document.Add(new iTextSharp.text.Paragraph("Pavithra C"));
        document.Add(new iTextSharp.text.Paragraph("Skills: SQL, Power BI, Excel"));
        document.Close();
        ms.Position = 0;

        var extractor = new DocumentResumeTextExtractor(NullLogger<DocumentResumeTextExtractor>.Instance);
        var text = await extractor.ExtractAsync(ms, "Pavithra_Resume.pdf", CancellationToken.None);

        Assert.NotNull(text);
        Assert.Contains("Pavithra C", text);
        Assert.Contains("Power BI", text);
    }
}
