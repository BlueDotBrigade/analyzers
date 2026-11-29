namespace BlueDotBrigade.Analyzers.Dsl
{
    using System.Linq;

    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class IdentifierTokenizerTests
    {
        [TestMethod]
        [DataRow("recordList", "record|List")]
        [DataRow("RecordMetaDataStore", "Record|Meta|Data|Store")]
        [DataRow("TSVReader", "TSV|Reader")]
        [DataRow("TSVFormatter", "TSV|Formatter")]
        [DataRow("GUIHelper", "GUI|Helper")]
        [DataRow("OBTSVS", "OBTSVS")]
        [DataRow("XValue", "X|Value")]
        [DataRow("IOStream", "IO|Stream")]
        [DataRow("BUILD_NUMBER", "BUILD|NUMBER")]
        [DataRow("_metaDataCount", "meta|Data|Count")]
        [DataRow("__value__", "value")]
        [DataRow("Utf8Text", "Utf|8|Text")]
        [DataRow("Base64", "Base|64")]
        [DataRow("Int32Value", "Int|32|Value")]
        [DataRow("value", "value")]
        [DataRow("Value_2_Count", "Value|2|Count")]
        [DataRow("数据Cust", "数据|Cust")]
        [DataRow("नाम", "नाम")]
        [DataRow("cafe\u0301Cust", "cafe\u0301|Cust")]
        public void Split_ReturnsWords(string identifier, string expected)
        {
            var words = IdentifierTokenizer.Split(identifier)
                .Select(w => identifier.Substring(w.Start, w.Length));

            Assert.AreEqual(expected, string.Join("|", words));
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("_")]
        [DataRow("___")]
        public void Split_ReturnsNoWords_When_IdentifierHasNoLettersOrDigits(string identifier)
        {
            Assert.AreEqual(0, IdentifierTokenizer.Split(identifier).Count);
        }
    }
}
