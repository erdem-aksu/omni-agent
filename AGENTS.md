## Rules
- Do not add comments that simply restate what the code does; no comments for obvious variable assignments, loops, or method calls; use `// ignore` in catch blocks for intentional exception suppression
- Avoid multiple enumerations of the same collection
- Follow existing project code styles exactly; analyze similar files in the same module and match their patterns, naming conventions, structure, and architecture
- Use C# 12+ syntax: `null!`, `= new()`, `= []`, file-scoped namespaces, `field` keyword in property patterns, `required` properties
- Prefer `var` for local variable declarations when the type is obvious from the right-hand side; otherwise, use explicit types
- Use expression-bodied members for single-line methods and properties
- Prefer pattern matching over `as` casts followed by null checks
- Use string interpolation instead of `String.Format` or concatenation
- Use `nameof` operator instead of hard-coded strings for member names
- Use `using` declarations instead of `using` statements where applicable
- Prefer `foreach` loops over `for` loops when iterating collections
- Use `async` and `await` for asynchronous operations; avoid blocking calls like `.Result` or `.Wait()`
- Consider performance implications; avoid unnecessary iterations, allocations, or database calls
- Prefer CRLF line endings with UTF-8 without BOM encoding; when editing files from the shell use `perl -pi` instead of `sed -i` (MSYS sed strips CRLF), or edit with pwsh or the edit tool
- No trailing newlines at the end of .cs files; ensure the last line of code is the last line of the file
- Do not use terminal command tools if it is not fully necessary(eg file actions), use other provided tools instead if exists

#### Running tests fast
Build once, then run the five test projects in parallel without rebuilding (about 54 s instead of about 84 s; the EntityFrameworkCore tests are the slowest at about 52 s). Rebuild first whenever code changed, because `--no-build` runs the existing DLLs:
```bash
dotnet build
for p in Domain Agent Application EntityFrameworkCore Blazor; do (dotnet test test/OmniAgent.$p.Tests/OmniAgent.$p.Tests.csproj --no-build -nologo -v q 2>&1 | grep -E "Passed!|Failed!|error" | sed "s/^/$p: /") & done; wait
```
While iterating, run only the affected projects, or one class with `--filter "FullyQualifiedName~ClassName"`.

#### Optimize imports (Rider MCP)
Rider MCP has no `optimize_imports` tool and `reformat_file` does not remove unused usings. Emulate it after editing or creating `.cs` files (only the files changed in the current task, unless asked for a wider scope):
1. Run `lint_files` with `min_severity: "warning"` (single file: `get_file_problems`) and collect findings described as "Using directive is not required by the code and can be safely removed"
2. Remove exactly those `using` lines; do not add missing usings and do not touch `global using` directives unless Rider flagged them
3. Sort the remaining directives: `System` and `System.*` first, then the rest alphabetically, with a blank line before the namespace; match neighboring files if they differ
4. Run `reformat_file`, then re-run the lint to confirm no unused-using findings remain; CRLF and no-trailing-newline rules still apply

#### EditorConfig settings
```.editorconfig
[*]
charset = utf-8
end_of_line = crlf
trim_trailing_whitespace = false
insert_final_newline = false
indent_style = space
indent_size = 4

# ReSharper properties
resharper_autodetect_indent_settings = true
resharper_braces_for_for = required
resharper_braces_for_foreach = required
resharper_braces_for_ifelse = required
resharper_braces_for_while = required
resharper_braces_redundant = false
resharper_csharp_blank_lines_around_single_line_invocable = 1
resharper_csharp_keep_blank_lines_in_declarations = 1
resharper_csharp_max_line_length = 100
resharper_csharp_wrap_after_declaration_lpar = true
resharper_csharp_wrap_after_invocation_lpar = true
resharper_csharp_wrap_arguments_style = chop_if_long
resharper_csharp_wrap_before_binary_opsign = true
resharper_csharp_wrap_before_invocation_rpar = true
resharper_csharp_wrap_lines = false
resharper_csharp_wrap_parameters_style = chop_if_long
resharper_formatter_off_tag = @formatter:off
resharper_formatter_on_tag = @formatter:on
resharper_formatter_tags_enabled = true
resharper_keep_existing_attribute_arrangement = true
resharper_no_indent_inside_elements = html,thead,tbody,tfoot
resharper_no_indent_inside_if_element_longer_than = 1000000
resharper_place_single_method_argument_lambda_on_same_line = false
resharper_show_autodetect_configure_formatting_tip = false
resharper_use_indent_from_vs = false
resharper_wrap_chained_method_calls = chop_if_long
```