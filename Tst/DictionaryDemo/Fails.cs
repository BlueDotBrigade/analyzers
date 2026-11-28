namespace DictionaryDemo
{
    // BDB001, vocabulary: each name uses a blocked term.
    public class TSVReader
    {
        public int MetaDataSize { get; set; }

        public string LastTimeStamp { get; set; } = string.Empty;

        public void DeselectAll()
        {
        }
    }

    // CA1704, spelling: 'Mesurement' is misspelled, and 'Cnt' is listed as unrecognized.
    public class Mesurement
    {
        public int RowCnt { get; set; }
    }
}
