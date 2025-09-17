using ClosedXML.Excel;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

class AIAgent
{
    private static readonly string endpoint = ""; //"https://<your-openai-endpoint>.openai.azure.com/";
    private static readonly string apiKey = ""; //"<your-api-key>";
    private static readonly string deploymentName = ""; //"<your-deployment-name>";

    static async Task Main(string[] args)
    {
        string directoryName = "Files";
        string pdfName = "ML100850391.pdf";
        string questionFileName = "questions.xlsx";
        string updatedPdfPath = $"{directoryName}/Updated_{pdfName}";

        Console.WriteLine("Loading the document: " + pdfName);
        string documentText = ExtractTextFromPdf($"{directoryName}/{pdfName}");
        Console.WriteLine("Reading questions from " + questionFileName);
        string[] questions = ReadQuestionsFromExcel($"{directoryName}/{questionFileName}");

        Console.WriteLine("Calling Azure OpenAI to analyze and update the document...");
        string prompt = BuildPrompt(documentText, questions);
        string response = await CallAzureOpenAI(prompt);

        // Parse the response to extract the updated document and save it
        string updatedText = response;
        int markerIndex = response.IndexOf("**Updated Document:**");
        if (markerIndex != -1)
        {
            updatedText = response.Substring(markerIndex + "**Updated Document:**".Length).Trim();
            Console.WriteLine("\nAnalysis result:\n" + response.Substring(0, markerIndex).Trim());
            Console.WriteLine();

            WriteTextToPdf(updatedText, updatedPdfPath);
            Console.WriteLine("Updated document saved to: " + updatedPdfPath);
        }
        else
        {
            Console.WriteLine("No updates made to the document. Reason:\n" + response);
        }
    }

    static string ExtractTextFromPdf(string path)
    {
        var sb = new StringBuilder();
        using var document = UglyToad.PdfPig.PdfDocument.Open(path);
        foreach (var page in document.GetPages())
        {
            sb.AppendLine(page.Text);
        }
        return sb.ToString();
    }

    static string[] ReadQuestionsFromExcel(string path)
    {
        var questions = new List<string>();
        using var workbook = new XLWorkbook(path);
        var worksheet = workbook.Worksheet(1);
        foreach (var row in worksheet.RowsUsed())
        {
            var question = row.Cell(1).GetString();
            if (!string.IsNullOrWhiteSpace(question))
                questions.Add(question);
        }
        return questions.ToArray();
    }

    static string BuildPrompt(string documentText, string[] questions)
    {
        var sb = new StringBuilder();
        sb.AppendLine("\nDocument:\n" + documentText);
        sb.AppendLine("\nQuestions:");
        foreach (var q in questions)
        {
            sb.AppendLine("- " + q);
        }
        return sb.ToString();
    }

    static async Task<string> CallAzureOpenAI(string prompt)
    {
        using var client = new HttpClient();
        client.BaseAddress = new Uri(endpoint);
        client.DefaultRequestHeaders.Add("api-key", apiKey);

        var requestBody = new
        {
            messages = new[]
            {
                new { role = "system", content = "You are a helpful assistant. When users provide a draft document and a list of questions about this document. You should check if each question has answer in the document. If some questions have no answer, you should update the document with the smallest possible modification to answer all the listed questions clearly and accurately. If you update the document, the updated document must be after '**Updated Document:**'." },
                new { role = "user", content = prompt }
            },
        };

        var response = await client.PostAsJsonAsync($"/openai/deployments/{deploymentName}/chat/completions?api-version=2023-05-15", requestBody);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
    }
    static void WriteTextToPdf(string text, string outputPath)
    {
        // Ensure the output directory exists
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var writer = new FileStream(outputPath, FileMode.Create);
        using var pdf = new PdfDocument(new PdfWriter(writer));
        using var document = new Document(pdf);

        // Add text as paragraph to the PDF
        var paragraph = new Paragraph(text);
        document.Add(paragraph);
    }
}