using UglyToad.PdfPig;

namespace AiRagPortfolioApi.Services
{
    public class PdfService
    {
        public List<string> ExtractChunks(Stream pdfStream, int chunkSize = 500)
        {
            var fullText = string.Empty;
            using (var document = PdfDocument.Open(pdfStream))
            {
                foreach (var page in document.GetPages())
                {
                    fullText += page.Text + " ";
                }
            }

            // લખાણને શબ્દો મુજબ નાના ટુકડા (Chunks) માં વહેંચવું
            var words = fullText.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            var chunks = new List<string>();

            for (int i = 0; i < words.Length; i += chunkSize)
            {
                var chunk = string.Join(" ", words.Skip(i).Take(chunkSize));
                if (!string.IsNullOrWhiteSpace(chunk))
                {
                    chunks.Add(chunk);
                }
            }

            return chunks;
        }
    }
}
