using Microsoft.Extensions.VectorData;

namespace AiRagPortfolioApi.Model
{
    public class DocumentChunk
    {
        [VectorStoreKey]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [VectorStoreData]
        public string FileName { get; set; } = string.Empty;

        [VectorStoreData]
        public string Text { get; set; } = string.Empty;

        // text-embedding-3-small માટે vector size 1536 હોય છે
        [VectorStoreVector(1536)]
        public ReadOnlyMemory<float> Embedding { get; set; }
    }
}
