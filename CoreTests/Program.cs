using System.IO.Compression;
using System.Xml.Linq;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;

var failures = 0;
var passes = 0;

void Check(string name, bool condition, string detail = "")
{
    if (condition)
    {
        passes++;
        Console.WriteLine($"PASS  {name}");
    }
    else
    {
        failures++;
        Console.WriteLine($"FAIL  {name}  {detail}");
    }
}

Console.WriteLine("== Data ==");
Check("quotes >= 1000", QuoteService.Count >= 1000, $"count={QuoteService.Count}");
var mathUnits = CurriculumCatalog.UnitsFor("数学", "初三上", "人教版");
Check("math 9A units available", mathUnits.Count >= 3, string.Join(" | ", mathUnits));
Check("math 9A includes circle", mathUnits.Any(x => x.Contains("圆")), string.Join(" | ", mathUnits));
var variants = CurriculumCatalog.VersionsFor("数学");
Check("math versions contain 6+ editions", variants.Count >= 6, string.Join(",", variants));
Check("every subject has versions", SubjectPalette.Subjects.All(s => CurriculumCatalog.VersionsFor(s).Count > 0));

Console.WriteLine("== Stage progression ==");
Check("Dec 初三上 -> Jan 准初三下",
    StageProgression.CurrentAutoStage("初三上", new DateTime(2026, 12, 6), new DateTime(2027, 1, 5)) == "准初三下");
Check("Feb 准初三下 -> Mar 初三下",
    StageProgression.CurrentAutoStage("准初三下", new DateTime(2027, 2, 10), new DateTime(2027, 3, 5)) == "初三下");
Check("Jun 初三下 -> Jul 准高一上",
    StageProgression.CurrentAutoStage("初三下", new DateTime(2027, 6, 10), new DateTime(2027, 7, 5)) == "准高一上");
Check("Aug 准高一上 -> Sep 高一上",
    StageProgression.CurrentAutoStage("准高一上", new DateTime(2027, 8, 10), new DateTime(2027, 9, 5)) == "高一上");
Check("canonicalize strips prep", StageProgression.Canonicalize("准初三下") == "初三下");
Check("stage count is 24", StageProgression.Stages.Length == 24);
Check("high school parsing", StageProgression.Canonicalize("高二下") == "高二下");

Console.WriteLine("== Similarity ==");
var exact = SimilarityService.Compare("答案", "答案");
Check("exact answer is 100%", exact.IsPerfect && exact.Accuracy == 100, exact.Accuracy.ToString());
var partial = SimilarityService.Compare("abx", "abc");
Check("partial answer accuracy", Math.Abs(partial.Accuracy - 66.7) < 0.01, partial.Accuracy.ToString());
Check("partial has one wrong span", partial.UserSpans.Any(x => !x.Correct && x.Text.Contains('x')));
Check("truth parsing true", SimilarityService.ParseTruthValue("对") == true);
Check("truth parsing false", SimilarityService.ParseTruthValue("错误") == false);
Check("truth parsing unknown", SimilarityService.ParseTruthValue("也许") is null);

Console.WriteLine("== DOCX ==");
var outputDir = Path.Combine(AppContext.BaseDirectory, "out");
Directory.CreateDirectory(outputDir);
var docPath = Path.Combine(outputDir, "test-paper.docx");
if (File.Exists(docPath)) File.Delete(docPath);
var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
var paper = new ExamPaper
{
    Name = "云墨研题测试卷",
    Subject = "数学",
    Stage = "初三上",
    TextbookVersion = "人教版",
    Unit = "第二十四章 圆",
    IncludeStudentInfo = true,
    Questions =
    [
        new QuestionItem
        {
            Subject = "数学", Type = QuestionType.MultipleChoice, Content = "下列选项中为无理数的是（ ）",
            Answer = "B", Options = ["3", "√2", "0.5", "22/7"], CorrectOptionIndex = 1,
            ImagePaths = [iconPath]
        },
        new QuestionItem
        {
            Subject = "数学", Type = QuestionType.FillBlank, Content = "若 x² = 4，则 x = ______。", Answer = "±2"
        },
        new QuestionItem
        {
            Subject = "数学", Type = QuestionType.TrueFalse, Content = "圆的直径是半径的两倍。", Answer = "正确"
        },
        new QuestionItem
        {
            Subject = "数学", Type = QuestionType.Essay, Content = "证明：同弧所对的圆周角相等。", Answer = "连接圆心与弧端点，利用圆心角……"
        }
    ]
};
DocxExporter.Generate(paper, docPath);
Check("docx exists", File.Exists(docPath));
using (var zip = ZipFile.OpenRead(docPath))
{
    var names = zip.Entries.Select(x => x.FullName).ToList();
    Check("docx has document.xml", names.Contains("word/document.xml"));
    Check("docx has styles.xml", names.Contains("word/styles.xml"));
    Check("docx embeds image", names.Contains("word/media/image1.png"));
    Check("docx has no duplicate entries", names.Count == names.Distinct().Count());
    var documentEntry = zip.GetEntry("word/document.xml")!;
    using var stream = documentEntry.Open();
    var document = XDocument.Load(stream);
    XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    var text = string.Concat(document.Descendants(w + "t").Select(x => x.Value));
    Check("title present", text.Contains("云墨研题测试卷"));
    Check("student line present", text.Contains("班级：___________"));
    Check("questions present", text.Contains("下列选项中为无理数的是"));
    Check("choice options present", text.Contains("√2"));
    Check("essay present", text.Contains("同弧所对的圆周角相等"));
    Check("drawing present", document.Descendants().Any(x => x.Name.LocalName == "drawing"));
    Check("essay blank space present", document.Descendants(w + "p").Count() >= 12);
}
Console.WriteLine($"DOCX: {docPath}");

Console.WriteLine();
Console.WriteLine($"RESULT: {passes} passed, {failures} failed");
return failures == 0 ? 0 : 1;
