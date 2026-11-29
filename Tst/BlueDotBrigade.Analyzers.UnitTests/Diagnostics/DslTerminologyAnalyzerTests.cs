using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;
using BlueDotBrigade.DatenLokator.TestTools;

namespace BlueDotBrigade.Analyzers.Diagnostics
{
    [TestClass]
    public class DslTerminologyAnalyzerTests
    {
        [TestMethod]
        public async Task NoDiagnostics_When_NoBlockedTerms()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = new Daten().AsString("code-clean.cs")
            };

            var xml = new Daten().AsString("dsl-simple.xml");
            // Project-level DSL (simulated) that does not block anything in code
            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", xml));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));
            await test.RunAsync();
        }

        [TestMethod]
        public async Task ReportsDiagnostics_For_Blocked_Terms_ProjectLevel()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = new Daten().AsString("code-violations.cs"),
            };

            // Project-level DSL blocks Client/Cust
            var xmlProject = new Daten().AsString("dsl-prefer-customer.xml");
            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", xmlProject));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5,21,5,32)); // ClientValue contains Client

            await test.RunAsync();
        }

        [TestMethod]
        public async Task Uses_SolutionLevel_When_ProjectLevel_Missing()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = new Daten().AsString("code-violations.cs"),
            };

            // Only solution-level DSL provided
            var xmlSolution = new Daten().AsString("dsl-prefer-customer.xml");
            test.TestState.AdditionalFiles.Add(("SolutionRoot/dsl.config.xml", xmlSolution));

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5,21,5,32));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task ProjectLevel_Overrides_SolutionLevel()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = new Daten().AsString("code-violations.cs"),
            };

            // Project-level DSL that blocks nothing relevant
            var xmlProject = new Daten().AsString("dsl-simple.xml");
            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", xmlProject));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));

            // Solution-level DSL would block 'Client'
            var xmlSolution = new Daten().AsString("dsl-prefer-customer.xml");
            test.TestState.AdditionalFiles.Add(("SolutionRoot/dsl.config.xml", xmlSolution));

            // Expect no diagnostics because project-level overrides
            await test.RunAsync();
        }

        [TestMethod]
        public async Task Missing_Dsl_File_Reports_BDB000_Only()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = new Daten().AsString("code-violations.cs"),
            };

            // No DSL files -> expect only configuration warning BDB000 (no BDB001)
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB000"));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task Invalid_Xml_Dsl_File_Reports_BDB002_Only()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = """
namespace Sample;

public class OrderService
{
    private int ClientValue;
}
""",
            };

            const string invalidXml = """
<dsl>
  <term prefer="Timestamp" block="TimeStamp" case="sensitive">
</dsl>
""";

            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", invalidXml));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB002").WithLocation("src/TestProj/dsl.config.xml", 3, 3));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task Incomplete_Term_Reports_BDB002_Only()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = """
namespace Sample;

public class OrderService
{
    private int ClientValue;
}
""",
            };

            const string incompleteTermXml = """
<dsl>
  <term prefer="Customer" case="sensitive"/>
</dsl>
""";

            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", incompleteTermXml));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB002").WithLocation("src/TestProj/dsl.config.xml", 2, 4));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task Unsupported_Root_Reports_BDB002_Only()
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = """
namespace Sample;

public class OrderService
{
    private int ClientValue;
}
""",
            };

            // A typo in the root element must not leave the analyzer running silently with no rules.
            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", "<ds1/>"));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB002").WithLocation("src/TestProj/dsl.config.xml", 1, 2));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task ClassName_Pass_When_UsingPreferredTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Customer
{
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task FieldName_Pass_When_UsingPreferredTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    private int CustomerCount;
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task PropertyName_Pass_When_UsingPreferredTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public string PreferredCustomer { get; set; }
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task MethodName_Pass_When_UsingPreferredTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public void CustomerInfluencer() { }
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task ParameterName_Pass_When_UsingPreferredTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public void Process(string PreferredCustomer) { }
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task LocalVariableName_Pass_When_UsingPreferredTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public void Process()
    {
        var customerValue = 0;
    }
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task ClassName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Cust
{
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(3,14,3,18));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task FieldName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    private int CustCount;
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5,17,5,26));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task PropertyName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public string PreferredCust { get; set; }
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5,19,5,32));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task MethodName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public void CustInfluencer() { }
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5,17,5,31));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task ParameterName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public void Process(string PreferredCust) { }
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5,32,5,45));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task LocalVariableName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateTest("""
namespace Sample;

public class Example
{
    public void Process()
    {
        var CustValue = 0;
    }
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(7,13,7,22));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task NamespaceName_Fail_ForEachDeclarationAndBlockedPart()
        {
            var test = CreateInlineTest("""
namespace Company.CustSpace.CustArea;
public class One { }
""");
            test.TestState.Sources.Add(("Second.cs", """
namespace Company.CustSpace.CustArea
{
    public class Two { }
}
"""));

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(1, 19, 1, 28));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(1, 29, 1, 37));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithLocation("Second.cs", 1, 19));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithLocation("Second.cs", 1, 29));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task TypeParameterName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateInlineTest("""
namespace Sample;

public class Holder<CustItem> { }
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(3, 21, 3, 29));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task LocalFunctionName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateInlineTest("""
namespace Sample;

public class Example
{
    public int Process()
    {
        int CustLocalFunction() => 1;
        return CustLocalFunction();
    }
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(7, 13, 7, 30));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task LambdaParameterName_Fail_When_UsingBlockedTerm()
        {
            var test = CreateInlineTest("""
namespace Sample;

public class Example
{
    public void Process()
    {
        System.Func<int, int> simple = CustInput => CustInput;
        System.Func<int, int, int> parenthesized = (CustFirst, CustSecond) => 1;
    }
}
""");

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(7, 40, 7, 49));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(8, 53, 8, 62));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(8, 64, 8, 74));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task GeneratedCode_Excludes_NewNameKinds()
        {
            var test = CreateInlineTest("""
// <auto-generated/>
namespace Company.CustSpace;

public class Holder<CustItem>
{
    public void Process()
    {
        int CustLocalFunction() => 1;
        System.Func<int, int> transform = CustLambda => 1;
    }
}
""");

            await test.RunAsync();
        }

        [TestMethod]
        public async Task FieldParameterAndLocal_Fail_When_UsingCamelCaseFormOfBlockedTerm()
        {
            const string xml = """
<dsl>
  <term prefer="Metadata" block="MetaData" case="sensitive" />
</dsl>
""";
            var test = CreateInlineTest("""
namespace Demo;

public class Example
{
    private int _metaDataCount;

    public void Process(string metaData)
    {
        var metadataCount = 0;
    }
}
""", xml);

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5, 17, 5, 31)
                    .WithArguments("_metaDataCount", "metaData", " Instead, use: 'metadata'"));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(7, 32, 7, 40)
                    .WithArguments("metaData", "metaData", " Instead, use: 'metadata'"));

            await test.RunAsync();
        }

        [TestMethod]
        public async Task FieldName_SuggestsLowerCaseAcronym_When_PreferredTermIsAcronym()
        {
            const string xml = """
<dsl>
  <term prefer="XML" block="MetaData" case="sensitive" />
</dsl>
""";
            var test = CreateInlineTest("""
namespace Demo;

public class RecordMetaDataStore
{
    private int _metaDataCount;
}
""", xml);

            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(3, 14, 3, 33)
                    .WithArguments("RecordMetaDataStore", "MetaData", " Instead, use: 'XML'"));
            test.ExpectedDiagnostics.Add(
                CSharpAnalyzerVerifier.Diagnostic("BDB001").WithSpan(5, 17, 5, 31)
                    .WithArguments("_metaDataCount", "metaData", " Instead, use: 'xml'"));

            await test.RunAsync();
        }

        private static CSharpAnalyzerVerifier.Test CreateTest(string code)
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = code,
            };

            var xml = new Daten().AsString("dsl-prefer-customer-block-cust.xml");

            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", xml));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));

            return test;
        }

        private const string CustomerDsl = """
<?xml version="1.0" encoding="utf-8"?>
<dsl>
  <term prefer="Customer" block="Cust" case="sensitive" />
</dsl>
""";

        private static CSharpAnalyzerVerifier.Test CreateInlineTest(string code, string xml = CustomerDsl)
        {
            var test = new CSharpAnalyzerVerifier.Test
            {
                TestCode = code,
            };

            test.TestState.AdditionalFiles.Add(("src/TestProj/dsl.config.xml", xml));
            test.TestState.AdditionalFiles.Add(("/.editorconfig", "build_property.MSBuildProjectDirectory = src/TestProj"));

            return test;
        }
    }
}
