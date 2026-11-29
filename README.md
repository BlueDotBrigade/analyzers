# BlueDotBrigade.Analyzers

Enforces domain-specific naming consistency in C# codebases using a simple XML-based Domain-Specific Language (DSL).

---

## 🧩 Overview

The analyzer scans identifiers (types, methods, fields, properties, and variables) for disallowed terms defined in a DSL configuration file and reports compile-time diagnostics when blocked words appear.

If the DSL file isn’t found, the analyzer reports a configuration warning and runs with an empty rule set (no identifiers are flagged). No files are written to disk by the analyzer.

---

## 🚨 Diagnostics

- `BDB000` — Expected DSL file not found.
- `BDB001` — Identifier contains a blocked term from the DSL.
- `BDB002` — DSL file exists but is invalid: malformed XML, a root element other than `<dsl>` or `<Dictionary>`, or a `<term>` without `prefer` or a blocked term. The diagnostic points to the line in the DSL file.

---

## ⚙️ Example DSL Configuration

```xml
<dsl>
  <!-- One-off -->
  <term prefer="Customer" block="Client" case="sensitive"/>

  <!-- One-to-many -->
  <term prefer="Customer" case="sensitive">
    <alias block="Client"/>
    <alias block="Cust"/>
  </term>
</dsl>
```

### Rules

* `prefer` — the preferred or canonical term
* `block` — a forbidden or deprecated term
* `case` — optional; defaults to `sensitive` (`insensitive` also supported)
* `alias` — nested element for multiple blocked terms

### How a blocked term is matched

The analyzer splits each identifier into words, and a blocked term matches only a whole word or a run of whole words. A word ends:

* where a lower-case letter is followed by a capital: `recordList` is `record` + `List`;
* at the end of a run of capitals followed by a capital and a lower-case letter: `TSVReader` is `TSV` + `Reader`;
* at an underscore, or where letters and digits meet: `BUILD_NUMBER` is `BUILD` + `NUMBER`, and `Utf8Text` is `Utf` + `8` + `Text`.

| Identifier | Blocked term | Reported? |
|---|---|---|
| `TSVFormatter` | `TSV` | Yes: the word `TSV` |
| `RecordMetaDataStore` | `MetaData` | Yes: the words `Meta` + `Data` |
| `OBTSVS` | `TSV` | No: `TSV` isn't a word in it |
| `GUIHelper` | `UI` | No: the word is `GUI` |
| `ClientName` | `Cli` | No: the word is `Client` |

A blocked term at the start of the preferred term isn't reported either: blocking `Meta` and preferring `MetaData` allows `RecordMetaDataStore`.

Limits:

* A blocked term must start and end with a letter or digit: an underscore separates words and is never part of one, so `m_` and `_tmp` match nothing.
* A plural acronym, or an acronym straight after an interface's `I`, isn't a word of its own: `TSV` isn't matched in `GetTSVs` (`Get` + `TS` + `Vs`) or `ITSVReader` (`ITSV` + `Reader`).

### Camel case

Fields, parameters and locals start with a lower-case letter, so a case-sensitive term also matches when only its first letter's case differs. The rest of the term stays case-sensitive, and the suggestion follows the identifier's first letter. With `<term prefer="Metadata" block="MetaData" case="sensitive"/>`:

| Identifier | Reported? |
|---|---|
| `RecordMetaDataStore` | Yes: use `Metadata` |
| `_metaDataCount`, `metaData` | Yes: use `metadata` |
| `metadataCount`, `Metadata` | No: the preferred term |

You don't need an `alias` for each camel-case form. A preferred acronym is allowed, and suggested, all in lower case, as .NET writes it in camel case: preferring `HTTP` and blocking `Http` allows `httpClient`, and preferring `XML` suggests `xml` for `_metaDataCount`.

Write the blocked term in Pascal case, and its camel-case form is matched for you. A rule whose two terms differ only in the first letter, such as blocking `IOS` and preferring `iOS`, matches the exact case instead.

---

## 🧱 Installation

Add the NuGet package to any project or solution:

```bash
dotnet add package BlueDotBrigade.Analyzers
```

---

## 📁 Configuration (solution-level and project-level)

The analyzer supports a shared DSL and per-project overrides. By default, the expected filename is `dsl.config.xml`. You can change it by setting the `AnalyzerDslFileName` property.

Precedence:
- Project-level DSL takes precedence over the solution-level DSL.

How it is wired (best practice for .NET10 analyzers):
- The analyzer package exposes two compiler-visible properties: `AnalyzerDslFileName` and `MSBuildProjectDirectory`.
- The analyzer project configures `AdditionalFiles` so the compiler sees:
 - `$(SolutionDir)$(AnalyzerDslFileName)` when it exists (shared/solution-level)
 - `$(MSBuildProjectDirectory)\$(AnalyzerDslFileName)` when it exists (project-level)
- The analyzer prefers the project-local file when both are present.

To opt into a custom filename, define in your solution’s `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <AnalyzerDslFileName>dsl.config.xml</AnalyzerDslFileName>
  </PropertyGroup>
</Project>
```

Place your files accordingly:
- Solution-level: `$(SolutionDir)/dsl.config.xml`
- Project-level: `$(ProjectDir)/dsl.config.xml`

If neither file exists, you’ll see warning `BDB000` with a sample DSL, and no identifiers will be flagged.

### One file for spelling and vocabulary

> **Proof of concept (#15).** The design is not decided: this tries one of the candidates in #15.

A project that also runs Text.Analyzers (CA1704, spelling) can keep its terms in the Code Analysis dictionary that Text.Analyzers reads, Microsoft's [dictionary format](https://learn.microsoft.com/previous-versions/visualstudio/visual-studio-2015/code-quality/how-to-customize-the-code-analysis-dictionary). Name it in `AnalyzerDslFileName`: its root element, `<Dictionary>`, tells the analyzer which format it is.

```xml
<Dictionary>
  <Words>
    <Recognized>
      <Word InsteadOf="TSV">Tsv</Word>
      <Word InsteadOf="MetaData">Metadata</Word>
      <Word InsteadOf="Deselect" Case="Insensitive">Unselect</Word>
    </Recognized>
    <Deprecated>
      <Term PreferredAlternate="Timestamp">TimeStamp</Term>
    </Deprecated>
  </Words>
</Dictionary>
```

- `InsteadOf` lists the terms a word replaces, separated by spaces. `Case="Insensitive"` matches any case.
- Microsoft's own `Deprecated` terms are read too, so an existing FxCop dictionary works with no edits.
- Text.Analyzers reads only each word's text, so it ignores both attributes and `Deprecated`. Don't nest elements inside `<Word>`: Text.Analyzers would read their text as part of the word.
- Text.Analyzers finds the file only if its name contains "custom" or "dictionary".

`Tst/DictionaryDemo` shows both analyzers reading one file.

---

## 🛠 Command-line helper

The repository includes a small console utility (`BlueDotBrigade.Analyzers.Tool`) that can scaffold the sample DSL configuration
file the analyzer expects.

Common usage examples:

```bash
# Print the XML to the console
dotnet run --project Src/BlueDotBrigade.Analyzers.Tool -- generate-dsl --stdout

# Write the XML to the default dsl.config.xml in the current directory
dotnet run --project Src/BlueDotBrigade.Analyzers.Tool -- generate-dsl

# Overwrite or place the DSL file in a custom location
dotnet run --project Src/BlueDotBrigade.Analyzers.Tool -- generate-dsl --output ./config/dsl.config.xml --force
```

Once packaged as a .NET tool you can invoke it as `bdb-analyzers generate-dsl` and pass the same options.

---

## 🥪 Testing

Unit tests use MSTest and `Microsoft.CodeAnalysis.Testing` harness.

- Tests provide `AdditionalFiles` directly to simulate solution-level and project-level configurations.
- The analyzer uses `MSBuildProjectDirectory` (exposed to the compiler) to prefer project-level when both are present.

Run all tests with:

```bash
dotnet test
```

---

## 🔍 Requirements

* .NET SDK10.0+
* Visual Studio2022 (v17.10+) or newer

---

## 🧯 Overriding or Suppressing Rules

Same approaches as standard Roslyn analyzers: `#pragma`, `[SuppressMessage]`, and `.editorconfig` severity configuration.
