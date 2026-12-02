using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ibms
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                var store = new LocalStore();
                using (store.OpenLock())
                using (var editor = new Editor(store))
                    Application.Run(editor);
            }
            catch (Exception error)
            {
                MessageBox.Show("Não foi possível abrir o editor. Verifique se já está aberto.\n\n" + error.Message,
                    "IBMs | Administração", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    internal sealed class Editor : Form
    {
        private readonly LocalStore store;
        private Workspace workspace;
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly DataGridView[] grids = new DataGridView[3];
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(4, 7, 0, 0) };
        private readonly FlowLayoutPanel rowActions = Toolbar();
        private readonly FlowLayoutPanel dataActions = Toolbar();
        private bool busy;

        public Editor(LocalStore store)
        {
            this.store = store;
            workspace = store.Load();
            Text = "IBMs | Administração";
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(790, 450);
            ClientSize = new Size(980, 600);
            BackColor = Color.White;
            var layout = new TableLayoutPanel
            {
                RowCount = 4, ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            for (int i = 0; i < grids.Length; i++)
            {
                var tab = new TabPage(IbmData.Headings[i]);
                grids[i] = CreateGrid();
                tab.Controls.Add(grids[i]);
                tabs.TabPages.Add(tab);
            }

            Button(rowActions, "Inserir linha", AddRow);
            Button(rowActions, "Excluir linhas selecionadas", DeleteSelected);
            Button(dataActions, "Importar arquivo", Import);
            Button(dataActions, "Exportar backup", Export);
            Button(dataActions, "Salvar no PC", Save);
            Button(dataActions, "Baixar do GitHub", async () => await RunRemoteAsync(DownloadAsync));
            Button(dataActions, "Publicar para tablets", async () => await RunRemoteAsync(PublishAsync));

            layout.Controls.Add(rowActions, 0, 0);
            layout.Controls.Add(tabs, 0, 1);
            layout.Controls.Add(dataActions, 0, 2);
            layout.Controls.Add(status, 0, 3);
            Controls.Add(layout);
            var data = IbmData.Parse(workspace.data, true);
            Fill(data);
            SetStatus(data.Count == 0 ? "Importe a base ou use Baixar do GitHub." : "Base local carregada. " + data.Accounting());
            FormClosing += OnClosing;
        }

        private static FlowLayoutPanel Toolbar()
        {
            return new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        }

        private void Button(FlowLayoutPanel toolbar, string text, Action action)
        {
            var button = new Button { AutoSize = true, Text = text, Padding = new Padding(5, 2, 5, 2) };
            button.Click += delegate
            {
                try { action(); }
                catch (Exception error) { ShowError(error); }
            };
            toolbar.Controls.Add(button);
        }

        private static DataGridView CreateGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                RowHeadersVisible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText,
                EnableHeadersVisualStyles = false
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(255, 216, 13);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 250, 250);
            grid.Columns.Add("sigla834", "SIGLA 834");
            grid.Columns.Add("ibm", "IBM");
            grid.Columns.Add("ciaAerea", "CIA AÉREA");
            for (int i = 0; i < grid.Columns.Count; i++)
            {
                grid.Columns[i].FillWeight = i == 2 ? 52 : 24;
                grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            }
            return grid;
        }

        private void Fill(IbmData data)
        {
            for (int i = 0; i < grids.Length; i++)
            {
                grids[i].Rows.Clear();
                foreach (var row in data.Tables[i]) grids[i].Rows.Add(row.sigla834, row.ibm, row.ciaAerea);
            }
        }

        private IbmData GetData()
        {
            var data = new IbmData();
            for (int i = 0; i < grids.Length; i++)
            {
                grids[i].EndEdit();
                foreach (DataGridViewRow row in grids[i].Rows)
                    data.Add(i, Convert.ToString(row.Cells[0].Value), Convert.ToString(row.Cells[1].Value),
                        Convert.ToString(row.Cells[2].Value));
            }
            return data;
        }

        private void AddRow()
        {
            var grid = grids[tabs.SelectedIndex];
            int index = grid.Rows.Add();
            grid.CurrentCell = grid.Rows[index].Cells[0];
            grid.Focus();
            grid.BeginEdit(false);
        }

        private void DeleteSelected()
        {
            var grid = grids[tabs.SelectedIndex];
            var selected = new System.Collections.Generic.SortedSet<int>(
                System.Collections.Generic.Comparer<int>.Create((first, second) => second.CompareTo(first)));
            foreach (DataGridViewCell cell in grid.SelectedCells) selected.Add(cell.RowIndex);
            if (selected.Count == 0 || !Confirm("Excluir " + selected.Count + " linha(s) da tabela atual?")) return;
            grid.EndEdit();
            foreach (int index in selected) grid.Rows.RemoveAt(index);
        }

        private void Import()
        {
            using (var dialog = new OpenFileDialog { Filter = "Backup ou tabela (*.json;*.csv)|*.json;*.csv" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var imported = Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase)
                    ? IbmData.ReadCsv(dialog.FileName, tabs.SelectedIndex)
                    : IbmData.Parse(File.ReadAllText(dialog.FileName, Encoding.UTF8), false);
                if (imported.Count == 0) throw new InvalidDataException("O arquivo não contém linhas para importar.");
                var data = GetData();
                if (data.Count > 0)
                {
                    var choice = MessageBox.Show(this,
                        "Importação: " + imported.Accounting() +
                        "\n\nSim: mesclar linhas com o rascunho.\nNão: substituir o rascunho.\nCancelar: voltar.",
                        Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);
                    if (choice == DialogResult.Cancel) return;
                    if (choice == DialogResult.Yes) data.Merge(imported);
                    else data = imported;
                }
                else data = imported;
                Fill(data);
                SetStatus("Dados importados. " + data.Accounting() + ". Use Salvar no PC para guardar.");
            }
        }

        private void Export()
        {
            var data = GetData();
            using (var dialog = new SaveFileDialog
            {
                Filter = "Backup JSON (*.json)|*.json",
                FileName = "IBMs_" + DateTime.Now.ToString("yyyy-MM-dd") + ".json"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dialog.FileName, data.ToJson(), new UTF8Encoding(false));
                SetStatus("Backup exportado. " + data.Accounting());
            }
        }

        private void Persist(string json, bool known, string sha)
        {
            if (workspace.data == json && workspace.remoteKnown == known && workspace.remoteSha == sha) return;
            var updated = new Workspace { data = json, remoteKnown = known, remoteSha = sha };
            store.Save(updated);
            workspace = updated;
        }

        private void Save()
        {
            var data = GetData();
            Persist(data.ToJson(), workspace.remoteKnown, workspace.remoteSha);
            SetStatus("Rascunho salvo no PC. " + data.Accounting());
        }

        private async Task DownloadAsync()
        {
            var local = GetData();
            using (var github = new GitHub(null))
            {
                SetStatus("Baixando a base do GitHub…");
                var remote = await github.ReadAsync();
                if (remote.Json == null)
                {
                    SetStatus("A primeira base ainda não foi publicada no GitHub.");
                    return;
                }
                var data = IbmData.Parse(remote.Json, true);
                string json = data.ToJson();
                if (local.Count > 0 && local.ToJson() != json &&
                    !Confirm("Substituir o rascunho pela base do GitHub? Exporte um backup antes se quiser preservar suas alterações."))
                {
                    SetStatus("Download cancelado. Rascunho preservado.");
                    return;
                }
                Persist(json, true, remote.Sha);
                Fill(data);
                SetStatus("Base do GitHub carregada. " + data.Accounting());
            }
        }

        private async Task PublishAsync()
        {
            var data = GetData();
            if (data.Count == 0) throw new InvalidOperationException("A base deve ter pelo menos uma linha para ser publicada.");
            if (!workspace.remoteKnown) throw new InvalidOperationException(
                "Use Baixar do GitHub antes de editar e publicar. Exporte um backup do rascunho se já tiver feito alterações.");
            if (!Confirm("Publicar no endereço de consulta dos tablets?\n\n" + data.Accounting())) return;
            var token = AskToken();
            if (string.IsNullOrEmpty(token)) return;
            string json = data.ToJson();
            if (Encoding.UTF8.GetByteCount(json) >= 1000000)
                throw new InvalidDataException("A base excede o tamanho suportado para publicação.");
            Persist(json, workspace.remoteKnown, workspace.remoteSha);
            SetStatus("Enviando a base ao GitHub…");
            using (var github = new GitHub(token))
            {
                var sha = await github.PublishAsync(json, workspace.remoteSha);
                Persist(json, true, sha);
            }
            SetStatus("Base enviada. A atualização no GitHub Pages pode levar alguns minutos. " + data.Accounting());
        }

        private string AskToken()
        {
            using (var dialog = new Form
            {
                Text = "Autorização do GitHub", ClientSize = new Size(490, 150),
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, Font = Font
            })
            {
                var label = new Label
                {
                    Text = "Cole o token do GitHub com permissão Contents: Read and write no repositório RaizenAgua/IBMs.",
                    Location = new Point(14, 14), Size = new Size(460, 45)
                };
                var field = new TextBox { Location = new Point(14, 62), Width = 460, UseSystemPasswordChar = true };
                var ok = new Button { Text = "Publicar", DialogResult = DialogResult.OK, Location = new Point(280, 108), AutoSize = true };
                var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(382, 108), AutoSize = true };
                dialog.Controls.AddRange(new Control[] { label, field, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                dialog.ActiveControl = field;
                return dialog.ShowDialog(this) == DialogResult.OK ? field.Text.Trim() : null;
            }
        }

        private async Task RunRemoteAsync(Func<Task> operation)
        {
            if (busy) return;
            busy = true;
            rowActions.Enabled = dataActions.Enabled = tabs.Enabled = false;
            try { await operation(); }
            catch (Exception error) { ShowError(error); }
            finally
            {
                rowActions.Enabled = dataActions.Enabled = tabs.Enabled = true;
                busy = false;
            }
        }

        private void SetStatus(string message) { status.Text = message; }

        private void ShowError(Exception error)
        {
            if (error is System.Net.Http.HttpRequestException || error is TaskCanceledException)
                SetStatus("Não foi possível conectar ao GitHub. O rascunho salvo permanece no PC.");
            else
                SetStatus("A operação não foi concluída.");
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private bool Confirm(string message)
        {
            return MessageBox.Show(this, message, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.OK;
        }

        private void OnClosing(object sender, FormClosingEventArgs args)
        {
            if (busy)
            {
                args.Cancel = true;
                return;
            }
            if (GetData().ToJson() == workspace.data) return;
            var choice = MessageBox.Show(this, "Salvar o rascunho local antes de fechar?", Text,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            args.Cancel = choice == DialogResult.Cancel;
            if (choice != DialogResult.Yes) return;
            try { Save(); }
            catch (Exception error) { args.Cancel = true; ShowError(error); }
        }
    }
}
