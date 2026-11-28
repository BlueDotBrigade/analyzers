namespace DictionaryDemo
{
    // Passes both analyzers: every word is spelled correctly, and none is blocked.
    public class TsvFormatter
    {
        public int MetadataSize { get; set; }

        public string LastTimestamp { get; set; } = string.Empty;

        public void UnselectAll()
        {
        }
    }
}
