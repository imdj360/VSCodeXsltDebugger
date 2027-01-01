# Launch `output` setting

**Why:** a user transforms XML to HTML and wants to open the result in VS Code's browser. Debug runs always write `out/<stylesheet>.out.xml`.

**Goal:** an optional `output` launch setting that sets the result file's full path, matching the CLI's `--output`.

**Non-goals:** changing the serialization format (`xsl:output` decides that), or making "Run Transform" write a file.

## Approaches

1. `outputExtension`: simplest to type, but only changes the extension.
2. **`output` path (chosen):** consistent with the CLI and also controls name and folder. Costs a longer setting.
3. Detect from `xsl:output`: no setup, but renames files for existing users. Added afterwards as the default when `output` is not set.

## Behaviour

- Without `output`, the result goes to `out/<stylesheet>.out.<ext>`, where the extension follows the `xsl:output` method (html/xhtml, text, json; otherwise xml), including in included and imported stylesheets.
- Relative paths resolve from the workspace folder. The extension does this after VS Code substitutes variables, otherwise `${fileDirname}` would look relative.
- Missing folders are created.
- Launch fails if `output` is the stylesheet, the input XML or an existing folder.
- CLI: `--launch-config` reads `output`; `--output` takes precedence. Only `${workspaceFolder}` can be expanded there, so other variables are an error rather than a literal folder name.

## Tests

Both engines through the DAP server, default path, rejected paths, and CLI precedence.
