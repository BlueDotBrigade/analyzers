namespace BlueDotBrigade.Analyzers.Diagnostics;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Xml;

using BlueDotBrigade.Analyzers.Dsl;
using BlueDotBrigade.Analyzers.Utilities;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// BDB001 flags identifiers whose names contain a blocked term (from DSL XML),
/// and suggests the preferred term where applicable.
///
/// Notes:
/// - No default in-memory DSL is used. If no DSL file is found, the analyzer warns (BDB000) and runs with no rules.
/// - DSL filename can be overridden by AnalyzerConfig/MSBuild: build_property.AnalyzerDslFileName (default: "dsl.config.xml").
/// - If multiple DSL files are present, the one under MSBuildProjectDirectory is preferred over solution-level.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DslTerminologyAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "BDB001";
    private static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Blocked term in identifier",
        messageFormat: "Identifier '{0}' contains blocked term '{1}'.{2}",
        category: "Naming",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Identifiers should not contain blocked terms. Use the preferred term instead where applicable.");

    private static readonly DiagnosticDescriptor MissingConfigRule = new(
        id: "BDB000",
        title: "DSL configuration not found",
        messageFormat: "Expected DSL file '{0}' not found. Analyzer will run with empty rules. Example DSL: {1}",
        category: "Configuration",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The analyzer did not find the DSL configuration file and will not flag any identifiers. Provide a DSL file to enable checks.",
        customTags: new[] { "CompilationEnd" });

    private static readonly DiagnosticDescriptor InvalidConfigRule = new(
        id: "BDB002",
        title: "DSL configuration is invalid",
        messageFormat: "DSL file '{0}' is invalid: {1}",
        category: "Configuration",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The analyzer found the DSL configuration file but could not parse it.",
        customTags: new[] { "CompilationEnd" });

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        => ImmutableArray.Create(Rule, MissingConfigRule, InvalidConfigRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(startCtx =>
        {
            var targetFileName = AnalyzerOptionsHelper.GetTargetFileName(startCtx.Options);
            var projectDir = AnalyzerOptionsHelper.GetProjectDirectory(startCtx.Options);
            var selected = AnalyzerOptionsHelper.SelectDslAdditionalText(startCtx.Options, targetFileName, projectDir);

            var rules = new List<TerminologyRule>();
            var invalidConfigMessage = string.Empty;
            var invalidConfigLocation = Location.None;

            if (selected is not null)
            {
                var text = selected.GetText();
                if (text is not null)
                {
                    try
                    {
                        rules = DslRuleParser.Parse(text.ToString());
                    }
                    catch (DslParseException ex)
                    {
                        invalidConfigMessage = ex.Message;
                        invalidConfigLocation = GetLocationForLineAndPosition(selected.Path, text, ex.LineNumber, ex.LinePosition);
                    }
                    catch (XmlException ex)
                    {
                        invalidConfigMessage = ex.Message;
                        invalidConfigLocation = GetLocationForLineAndPosition(selected.Path, text, ex.LineNumber, ex.LinePosition);
                    }
                }
                else
                {
                    invalidConfigMessage = $"Could not read DSL file '{selected.Path}'.";
                }
            }

            if (selected is null)
            {
                startCtx.RegisterCompilationEndAction(endCtx =>
                {
                    var diag = Diagnostic.Create(MissingConfigRule, Location.None, targetFileName, DslDefaults.DefaultDslXml);
                    endCtx.ReportDiagnostic(diag);
                });
            }
            else if (!string.IsNullOrWhiteSpace(invalidConfigMessage))
            {
                startCtx.RegisterCompilationEndAction(endCtx =>
                {
                    var diag = Diagnostic.Create(InvalidConfigRule, invalidConfigLocation, targetFileName, invalidConfigMessage);
                    endCtx.ReportDiagnostic(diag);
                });
            }

            var validator = new TerminologyValidator(rules);

            // Symbols
            startCtx.RegisterSymbolAction(symbolCtx =>
            {
                if (rules.Count == 0) return;

                var symbol = symbolCtx.Symbol;
                if (string.IsNullOrEmpty(symbol.Name) || symbol.Locations.Length == 0)
                    return;

                // Avoid duplicate diagnostics for properties: skip accessor methods.
                if (symbol is IMethodSymbol m && (m.MethodKind == MethodKind.PropertyGet || m.MethodKind == MethodKind.PropertySet))
                {
                    return;
                }
                if (symbol is IMethodSymbol localFunction && localFunction.MethodKind == MethodKind.LocalFunction)
                {
                    return;
                }
                if (symbol is IParameterSymbol parameter &&
                    parameter.ContainingSymbol is IMethodSymbol containingMethod &&
                    containingMethod.MethodKind == MethodKind.AnonymousFunction)
                {
                    return;
                }

                if (symbol.Kind == SymbolKind.Namespace)
                {
                    foreach (var location in symbol.Locations)
                    {
                        ReportIfViolation(symbolCtx.ReportDiagnostic, location, symbol.Name, validator);
                    }
                }
                else
                {
                    ReportIfViolation(symbolCtx.ReportDiagnostic, symbol.Locations[0], symbol.Name, validator);
                }

            }, SymbolKind.NamedType, SymbolKind.Method, SymbolKind.Field, SymbolKind.Property,
                SymbolKind.Parameter, SymbolKind.Namespace);

            // Locals (skip fields; handled by symbol action)
            startCtx.RegisterSyntaxNodeAction(syntaxCtx =>
            {
                if (rules.Count == 0) return;

                var declarator = (VariableDeclaratorSyntax)syntaxCtx.Node;
                if (declarator.Parent is VariableDeclarationSyntax vd && vd.Parent is FieldDeclarationSyntax)
                    return;

                var name = declarator.Identifier.ValueText;
                if (string.IsNullOrWhiteSpace(name))
                    return;

                ReportIfViolation(syntaxCtx.ReportDiagnostic, declarator.Identifier.GetLocation(), name, validator);

            }, SyntaxKind.VariableDeclarator);

            startCtx.RegisterSyntaxNodeAction(syntaxCtx =>
            {
                if (rules.Count == 0) return;

                var typeParameter = (TypeParameterSyntax)syntaxCtx.Node;
                ReportIfViolation(
                    syntaxCtx.ReportDiagnostic,
                    typeParameter.Identifier.GetLocation(),
                    typeParameter.Identifier.ValueText,
                    validator);

            }, SyntaxKind.TypeParameter);

            startCtx.RegisterSyntaxNodeAction(syntaxCtx =>
            {
                if (rules.Count == 0) return;

                var localFunction = (LocalFunctionStatementSyntax)syntaxCtx.Node;
                ReportIfViolation(
                    syntaxCtx.ReportDiagnostic,
                    localFunction.Identifier.GetLocation(),
                    localFunction.Identifier.ValueText,
                    validator);

            }, SyntaxKind.LocalFunctionStatement);

            startCtx.RegisterSyntaxNodeAction(syntaxCtx =>
            {
                if (rules.Count == 0) return;

                var parameter = (ParameterSyntax)syntaxCtx.Node;
                if (parameter.Parent is not LambdaExpressionSyntax &&
                    parameter.Parent?.Parent is not LambdaExpressionSyntax)
                {
                    return;
                }

                ReportIfViolation(
                    syntaxCtx.ReportDiagnostic,
                    parameter.Identifier.GetLocation(),
                    parameter.Identifier.ValueText,
                    validator);

            }, SyntaxKind.Parameter);
        });
    }

    private static void ReportIfViolation(Action<Diagnostic> report, Location location, string identifierName, TerminologyValidator validator)
    {
        var violatedRule = validator.GetViolation(identifierName);
        if (violatedRule is not null)
        {
            var suffix = violatedRule.Preferred is null ? string.Empty : $" Instead, use: '{violatedRule.Preferred}'";
            var diag = Diagnostic.Create(Rule, location, identifierName, violatedRule.Blocked, suffix);
            report(diag);
        }
    }

    private static Location GetLocationForLineAndPosition(string path, SourceText text, int? lineNumber, int? linePosition)
    {
        if (lineNumber is null || lineNumber.Value <= 0 || text.Lines.Count == 0)
        {
            return Location.None;
        }

        var lineIndex = Math.Min(lineNumber.Value - 1, text.Lines.Count - 1);
        var line = text.Lines[lineIndex];
        var characterIndex = 0;
        if (linePosition is not null && linePosition.Value > 0)
        {
            characterIndex = Math.Min(linePosition.Value - 1, line.End - line.Start);
        }

        var position = line.Start + characterIndex;
        var span = new TextSpan(position, 0);
        var linePositionSpan = new LinePositionSpan(new LinePosition(lineIndex, characterIndex), new LinePosition(lineIndex, characterIndex));
        return Location.Create(path, span, linePositionSpan);
    }
}
