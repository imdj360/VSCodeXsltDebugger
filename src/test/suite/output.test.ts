import * as assert from 'assert';
import * as fs from 'fs';
import * as os from 'os';
import * as path from 'path';
import * as vscode from 'vscode';

const XSL = 'xmlns:xsl="http://www.w3.org/1999/XSL/Transform"';

suite('Transform output file', function () {
  this.timeout(30000);

  let dir: string;
  let stylesheet: string;
  let xml: string;

  setup(async () => {
    dir = fs.realpathSync(fs.mkdtempSync(path.join(os.tmpdir(), 'xslt output-')));
    fs.mkdirSync(path.join(dir, 'lib'));
    stylesheet = path.join(dir, 'page.xslt');
    xml = path.join(dir, 'page.xml');
    fs.writeFileSync(path.join(dir, 'lib', 'shared.xslt'),
      `<xsl:stylesheet version="1.0" ${XSL}><xsl:template name="shared"><p>from-include</p></xsl:template></xsl:stylesheet>`);
    fs.writeFileSync(stylesheet,
      `<xsl:stylesheet version="1.0" ${XSL}><xsl:include href="lib/shared.xslt"/><xsl:output method="html"/>` +
      '<xsl:template match="/"><html><body><xsl:call-template name="shared"/></body></html></xsl:template></xsl:stylesheet>');
    fs.writeFileSync(xml, '<root/>');
    await vscode.window.showTextDocument(await vscode.workspace.openTextDocument(stylesheet));
  });

  teardown(async () => {
    await vscode.commands.executeCommand('workbench.action.closeAllEditors');
    fs.rmSync(dir, { recursive: true, force: true });
  });

  async function start(extra: object): Promise<boolean> {
    return vscode.debug.startDebugging(vscode.workspace.workspaceFolders?.[0], {
      type: 'xslt', request: 'launch', name: 'output test', stylesheet: '${file}', xml, ...extra
    });
  }

  async function run(extra: object): Promise<void> {
    let listener: vscode.Disposable | undefined;
    const terminated = new Promise<void>(resolve => {
      listener = vscode.debug.onDidTerminateDebugSession(() => resolve());
    });
    try {
      assert.ok(await start(extra), 'Debug session should start');
      await terminated;
    } finally {
      listener?.dispose();
    }
  }

  for (const engine of ['compiled', 'saxonnet']) {
    test(`${engine}: output can use VS Code variables`, async () => {
      await run({ engine, output: '${fileDirname}/result/${fileBasenameNoExtension}.html' });
      assert.match(fs.readFileSync(path.join(dir, 'result', 'page.html'), 'utf8'), /from-include/);
      assert.ok(!fs.existsSync(path.join(dir, 'out')), 'Default output should not be written');
    });

    test(`${engine}: extension follows xsl:output by default`, async () => {
      await run({ engine });
      assert.match(fs.readFileSync(path.join(dir, 'out', 'page.out.html'), 'utf8'), /from-include/);
    });
  }

  test('relative output starts at the workspace folder', async () => {
    const workspaceFolder = vscode.workspace.workspaceFolders?.[0]?.uri.fsPath;
    assert.ok(workspaceFolder, 'The test needs an open workspace folder');
    const expected = path.join(workspaceFolder, 'out', `${path.basename(dir)}.html`);
    try {
      await run({ output: `out/${path.basename(dir)}.html` });
      assert.match(fs.readFileSync(expected, 'utf8'), /from-include/);
    } finally {
      fs.rmSync(expected, { force: true });
    }
  });

  test('output that is not a string stops the launch', async () => {
    assert.strictEqual(await start({ output: 42 }), false);
  });

  test('output never overwrites the stylesheet', async () => {
    const before = fs.readFileSync(stylesheet, 'utf8');
    // VS Code throws instead of showing the error dialog while tests run.
    await assert.rejects(start({ output: '${file}' }), /would overwrite the stylesheet/);
    assert.strictEqual(fs.readFileSync(stylesheet, 'utf8'), before);
    assert.ok(!fs.existsSync(path.join(dir, 'out')), 'The transform should not run');
  });
});
