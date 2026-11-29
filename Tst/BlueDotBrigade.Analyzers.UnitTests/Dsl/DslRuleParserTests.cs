namespace BlueDotBrigade.Analyzers.Dsl
{
    using System.Linq;

    using Microsoft.VisualStudio.TestTools.UnitTesting;

    [TestClass]
    public class DslRuleParserTests
    {
        #region Code Analysis Dictionary

        [TestMethod]
        public void Parse_ReturnsRules_When_DictionaryWordHasInsteadOf()
        {
            const string xml = """
                <Dictionary>
                    <Words>
                        <Recognized>
                            <Word>Formatter</Word>
                            <Word InsteadOf="TSV">Tsv</Word>
                            <Word InsteadOf="MetaData metaData">Metadata</Word>
                            <Word InsteadOf="Deselect" Case="Insensitive">Unselect</Word>
                        </Recognized>
                    </Words>
                </Dictionary>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(4, rules.Count);
            Assert.AreEqual("TSV", rules[0].Blocked);
            Assert.AreEqual("Tsv", rules[0].Preferred);
            Assert.IsTrue(rules[0].CaseSensitive);
            Assert.AreEqual("MetaData", rules[1].Blocked);
            Assert.AreEqual("metaData", rules[2].Blocked);
            Assert.AreEqual("Metadata", rules[2].Preferred);
            Assert.AreEqual("Deselect", rules[3].Blocked);
            Assert.IsFalse(rules[3].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_DictionaryHasMicrosoftDeprecatedTerms()
        {
            // An existing FxCop dictionary works with no edits.
            const string xml = """
                <Dictionary>
                    <Words>
                        <Deprecated>
                            <Term PreferredAlternate="Timestamp">TimeStamp</Term>
                            <Term PreferredAlternate="Unselect" Case="Insensitive">Deselect</Term>
                        </Deprecated>
                    </Words>
                </Dictionary>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(2, rules.Count);
            Assert.AreEqual("TimeStamp", rules[0].Blocked);
            Assert.AreEqual("Timestamp", rules[0].Preferred);
            Assert.IsTrue(rules[0].CaseSensitive);
            Assert.IsFalse(rules[1].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsOneRule_When_TermIsBlockedInBothPlaces()
        {
            const string xml = """
                <Dictionary>
                    <Words>
                        <Recognized><Word InsteadOf="TSV">Tsv</Word></Recognized>
                        <Deprecated><Term PreferredAlternate="Tsv">TSV</Term></Deprecated>
                    </Words>
                </Dictionary>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
        }

        [TestMethod]
        public void Parse_ReturnsNoRules_When_DictionaryBlocksNothing()
        {
            const string xml = """
                <Dictionary>
                    <Words>
                        <Unrecognized><Word>Cnt</Word></Unrecognized>
                        <Recognized><Word>Tsv</Word></Recognized>
                        <Compound><Term CompoundAlternate="FileName">filename</Term></Compound>
                    </Words>
                </Dictionary>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(0, rules.Count);
        }

        #endregion

        #region Valid XML Parsing

        [TestMethod]
        public void Parse_ReturnsRules_When_SingleTermWithBlock()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Client", rules[0].Blocked);
            Assert.AreEqual("Customer", rules[0].Preferred);
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_TermWithAliases()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" case="sensitive">
                        <alias block="Client"/>
                        <alias block="Cust"/>
                    </term>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(2, rules.Count);
            Assert.AreEqual("Client", rules[0].Blocked);
            Assert.AreEqual("Customer", rules[0].Preferred);
            Assert.AreEqual("Cust", rules[1].Blocked);
            Assert.AreEqual("Customer", rules[1].Preferred);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_TermWithBlockAndAliases()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="sensitive">
                        <alias block="Cust"/>
                    </term>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(2, rules.Count);
            Assert.AreEqual("Client", rules[0].Blocked);
            Assert.AreEqual("Cust", rules[1].Blocked);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_CaseInsensitive()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="insensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.IsFalse(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_CaseAttributeMissing_DefaultsToSensitive()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsMultipleRules_When_MultipleTerms()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="sensitive"/>
                    <term prefer="FileName" block="Filename" case="sensitive"/>
                    <term prefer="MetaData" block="Metadata" case="insensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(3, rules.Count);

            var customerRule = rules.First(r => r.Preferred == "Customer");
            Assert.AreEqual("Client", customerRule.Blocked);
            Assert.IsTrue(customerRule.CaseSensitive);

            var fileNameRule = rules.First(r => r.Preferred == "FileName");
            Assert.AreEqual("Filename", fileNameRule.Blocked);
            Assert.IsTrue(fileNameRule.CaseSensitive);

            var metaDataRule = rules.First(r => r.Preferred == "MetaData");
            Assert.AreEqual("Metadata", metaDataRule.Blocked);
            Assert.IsFalse(metaDataRule.CaseSensitive);
        }

        #endregion

        #region Edge Cases

        [TestMethod]
        public void Parse_ReturnsEmptyList_When_EmptyDsl()
        {
            const string xml = "<dsl></dsl>";

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(0, rules.Count);
        }

        [TestMethod]
        public void Parse_ReturnsEmptyList_When_DslIsSelfClosing()
        {
            var rules = DslRuleParser.Parse("<dsl/>");

            Assert.AreEqual(0, rules.Count);
        }

        [TestMethod]
        [DataRow("<config><term prefer=\"Customer\" block=\"Client\"/></config>", "config")]
        [DataRow("<ds1/>", "ds1")]
        public void Parse_ThrowsDslParseException_When_RootIsNotSupported(string xml, string rootName)
        {
            var exception = Assert.ThrowsExactly<DslParseException>(() => DslRuleParser.Parse(xml));

            Assert.AreEqual(1, exception.LineNumber);
            Assert.AreEqual(2, exception.LinePosition);
            StringAssert.Contains(exception.Message, $"'{rootName}'");
        }

        [TestMethod]
        public void Parse_ThrowsDslParseException_When_PreferAttributeMissing()
        {
            const string xml = """
                <dsl>
                    <term block="Client" case="sensitive"/>
                </dsl>
                """;

            var exception = Assert.ThrowsExactly<DslParseException>(() => DslRuleParser.Parse(xml));

            Assert.AreEqual(2, exception.LineNumber);
            StringAssert.Contains(exception.Message, "'prefer'");
        }

        [TestMethod]
        public void Parse_ThrowsDslParseException_When_TermBlockAndAliasesAreMissing()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" case="sensitive"/>
                </dsl>
                """;

            try
            {
                DslRuleParser.Parse(xml);
                Assert.Fail("Expected DslParseException was not thrown");
            }
            catch (DslParseException exception)
            {
                Assert.AreEqual(2, exception.LineNumber);
                Assert.IsTrue(exception.Message.Contains("line 2, position", System.StringComparison.Ordinal));
            }
        }

        [TestMethod]
        public void Parse_SkipsAlias_When_BlockAttributeMissing()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" case="sensitive">
                        <alias/>
                        <alias block="Cust"/>
                    </term>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Cust", rules[0].Blocked);
        }

        [TestMethod]
        public void Parse_ThrowsXmlException_When_InvalidXml()
        {
            const string xml = "<dsl><term prefer=\"Customer\"";

            try
            {
                DslRuleParser.Parse(xml);
                Assert.Fail("Expected XmlException was not thrown");
            }
            catch (System.Xml.XmlException)
            {
                // Expected behavior
            }
        }

        #endregion

        #region Real-World Scenarios

        [TestMethod]
        public void Parse_HandlesDefaultDslXml()
        {
            var rules = DslRuleParser.Parse(DslDefaults.DefaultDslXml);

            // The default DSL has 2 terms (one with 1 block, one with 2 aliases)
            Assert.IsTrue(rules.Count >= 3);
        }

        [TestMethod]
        public void Parse_ReturnsRules_For_MetadataScenario()
        {
            const string xml = """
                <dsl>
                    <term prefer="MetaData" block="Metadata" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Metadata", rules[0].Blocked);
            Assert.AreEqual("MetaData", rules[0].Preferred);
        }

        [TestMethod]
        public void Parse_ReturnsRules_For_FileNameScenario()
        {
            const string xml = """
                <dsl>
                    <term prefer="FileName" block="Filename" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Filename", rules[0].Blocked);
            Assert.AreEqual("FileName", rules[0].Preferred);
        }

        #endregion

        #region Acronyms and Compound Words Configuration

        [TestMethod]
        public void Parse_ReturnsRules_For_AcronymScenario_IO()
        {
            const string xml = """
                <dsl>
                    <term prefer="IO" block="Io" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Io", rules[0].Blocked);
            Assert.AreEqual("IO", rules[0].Preferred);
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsRules_For_AcronymScenario_HTTP()
        {
            const string xml = """
                <dsl>
                    <term prefer="HTTP" block="Http" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Http", rules[0].Blocked);
            Assert.AreEqual("HTTP", rules[0].Preferred);
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsRules_For_MultipleAcronyms()
        {
            const string xml = """
                <dsl>
                    <term prefer="IO" block="Io" case="sensitive"/>
                    <term prefer="HTTP" block="Http" case="sensitive"/>
                    <term prefer="URL" block="Url" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(3, rules.Count);
            
            var ioRule = rules.First(r => r.Preferred == "IO");
            Assert.AreEqual("Io", ioRule.Blocked);
            
            var httpRule = rules.First(r => r.Preferred == "HTTP");
            Assert.AreEqual("Http", httpRule.Blocked);
            
            var urlRule = rules.First(r => r.Preferred == "URL");
            Assert.AreEqual("Url", urlRule.Blocked);
        }

        [TestMethod]
        public void Parse_ReturnsRules_For_CompoundWordsWithAliases()
        {
            const string xml = """
                <dsl>
                    <term prefer="MetaData" case="sensitive">
                        <alias block="Metadata"/>
                        <alias block="metadata"/>
                        <alias block="METADATA"/>
                    </term>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(3, rules.Count);
            Assert.IsTrue(rules.All(r => r.Preferred == "MetaData"));
            Assert.IsTrue(rules.Any(r => r.Blocked == "Metadata"));
            Assert.IsTrue(rules.Any(r => r.Blocked == "metadata"));
            Assert.IsTrue(rules.Any(r => r.Blocked == "METADATA"));
        }

        #endregion

        #region Snake_case and Special Character Scenarios

        [TestMethod]
        public void Parse_ReturnsRules_For_SnakeCaseTerms()
        {
            const string xml = """
                <dsl>
                    <term prefer="customer_id" block="cust_id" case="insensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("cust_id", rules[0].Blocked);
            Assert.AreEqual("customer_id", rules[0].Preferred);
            Assert.IsFalse(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_ReturnsRules_For_UpperCaseConstants()
        {
            const string xml = """
                <dsl>
                    <term prefer="CUSTOMER_ID" block="CUST_ID" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("CUST_ID", rules[0].Blocked);
            Assert.AreEqual("CUSTOMER_ID", rules[0].Preferred);
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        #endregion

        #region Edge Cases - Special Characters and Whitespace

        [TestMethod]
        public void Parse_ReturnsRules_When_PreferAttributeHasWhitespace()
        {
            // Note: Whitespace in prefer/block attributes is preserved as-is
            const string xml = """
                <dsl>
                    <term prefer="Customer " block="Client" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("Customer ", rules[0].Preferred);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_TermsContainNumbers()
        {
            const string xml = """
                <dsl>
                    <term prefer="IPv4" block="IP4" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("IP4", rules[0].Blocked);
            Assert.AreEqual("IPv4", rules[0].Preferred);
        }

        [TestMethod]
        public void Parse_ReturnsRules_When_TermsContainUnderscores()
        {
            const string xml = """
                <dsl>
                    <term prefer="_customer" block="_cust" case="sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual("_cust", rules[0].Blocked);
            Assert.AreEqual("_customer", rules[0].Preferred);
        }

        [TestMethod]
        public void Parse_HandlesMixedCaseAttributeValues()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="INSENSITIVE"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.IsFalse(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_HandlesSensitiveAttribute_ExplicitValue()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="Sensitive"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        [TestMethod]
        public void Parse_HandlesInvalidCaseAttribute_DefaultsToSensitive()
        {
            const string xml = """
                <dsl>
                    <term prefer="Customer" block="Client" case="invalid"/>
                </dsl>
                """;

            var rules = DslRuleParser.Parse(xml);

            Assert.AreEqual(1, rules.Count);
            // Invalid case value should default to sensitive
            Assert.IsTrue(rules[0].CaseSensitive);
        }

        #endregion
    }
}
