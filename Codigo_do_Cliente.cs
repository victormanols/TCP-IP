using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ClienteInspetor
{
    public class FormInspetor : Form
    {
        private TextBox txtLog;
        private TextBox txtMensagem;
        private TextBox txtIP;
        private TextBox txtLocalizacao;
        private Button btnConectar;
        private Button btnEnviarTexto;
        private Button btnEnviarArquivo;

        private TcpClient cliente;
        private NetworkStream stream;

        public FormInspetor()
        {
            ConfigurarInterface();
        }

        private void ConfigurarInterface()
        {
            this.Text = "Terminal do Inspetor - Monitoramento Rio Tietê";
            this.Size = new Size(500, 520);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Configurações de Conexão
            this.Controls.Add(new Label() { Text = "IP da Secretaria:", Location = new Point(10, 15), AutoSize = true });
            txtIP = new TextBox() { Text = "127.0.0.1", Location = new Point(110, 12), Width = 100 };
            
            this.Controls.Add(new Label() { Text = "Seu Local:", Location = new Point(10, 45), AutoSize = true });
            txtLocalizacao = new TextBox() { Text = "Salesópolis-SP", Location = new Point(110, 42), Width = 100 };

            btnConectar = new Button() { Text = "Conectar", Location = new Point(220, 10), Width = 100, Height = 52 };
            btnConectar.Click += async (sender, e) => await ConectarServidorAsync();

            // Log de histórico na tela
            txtLog = new TextBox()
            {
                Location = new Point(10, 80),
                Size = new Size(460, 280),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White
            };

            // Área de envio de mensagens
            txtMensagem = new TextBox() { Location = new Point(10, 370), Size = new Size(460, 20) };
            
            btnEnviarTexto = new Button() { Text = "Enviar Alerta", Location = new Point(10, 400), Width = 120, Enabled = false };
            btnEnviarTexto.Click += async (sender, e) => await EnviarTextoAsync();

            btnEnviarArquivo = new Button() { Text = "Enviar Evidência (Foto/Planilha)", Location = new Point(140, 400), Width = 200, Enabled = false };
            btnEnviarArquivo.Click += async (sender, e) => await EnviarArquivoAsync();

            this.Controls.Add(txtIP);
            this.Controls.Add(txtLocalizacao);
            this.Controls.Add(btnConectar);
            this.Controls.Add(txtLog);
            this.Controls.Add(txtMensagem);
            this.Controls.Add(btnEnviarTexto);
            this.Controls.Add(btnEnviarArquivo);
        }

        private void AdicionarLog(string mensagem)
        {
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {mensagem}{Environment.NewLine}");
        }

        private async Task ConectarServidorAsync()
        {
            try
            {
                AdicionarLog("Conectando à Secretaria...");
                btnConectar.Enabled = false;

                cliente = new TcpClient();
                await cliente.ConnectAsync(txtIP.Text, 5000);
                stream = cliente.GetStream();

                AdicionarLog("Conectado com sucesso!");
                btnEnviarTexto.Enabled = true;
                btnEnviarArquivo.Enabled = true;
            }
            catch (Exception ex)
            {
                AdicionarLog($"Erro ao conectar: {ex.Message}");
                btnConectar.Enabled = true;
            }
        }

        private async Task EnviarTextoAsync()
        {
            if (string.IsNullOrWhiteSpace(txtMensagem.Text)) return;

            try
            {
                string msgFormatada = $"[{txtLocalizacao.Text}] {txtMensagem.Text}";
                
                byte[] tipo = { 0x01 }; // 0x01 indica texto
                byte[] dados = Encoding.UTF8.GetBytes(msgFormatada);
                byte[] tamanhoDados = BitConverter.GetBytes(dados.Length); // 4 bytes com o tamanho do texto

                await stream.WriteAsync(tipo, 0, 1);
                await stream.WriteAsync(tamanhoDados, 0, 4);
                await stream.WriteAsync(dados, 0, dados.Length);

                AdicionarLog($"Enviado: {txtMensagem.Text}");
                txtMensagem.Clear();
            }
            catch (Exception ex)
            {
                AdicionarLog($"Erro ao enviar: {ex.Message}");
            }
        }

        private async Task EnviarArquivoAsync()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Selecione o arquivo para envio";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    btnEnviarArquivo.Enabled = false;
                    try
                    {
                        string caminho = ofd.FileName;
                        string nomeArquivo = Path.GetFileName(caminho);
                        AdicionarLog($"Enviando {nomeArquivo}...");

                        // 1. Tipo (0x02 = Arquivo)
                        await stream.WriteAsync(new byte[] { 0x02 }, 0, 1);

                        // 2. Tamanho e Nome do Arquivo
                        byte[] nomeBytes = Encoding.UTF8.GetBytes(nomeArquivo);
                        byte[] lenNome = BitConverter.GetBytes(nomeBytes.Length);
                        await stream.WriteAsync(lenNome, 0, 4);
                        await stream.WriteAsync(nomeBytes, 0, nomeBytes.Length);

                        // 3. Tamanho total do Arquivo
                        long tamanhoArquivo = new FileInfo(caminho).Length;
                        byte[] lenArquivo = BitConverter.GetBytes(tamanhoArquivo);
                        await stream.WriteAsync(lenArquivo, 0, 8);

                        // 4. Envia o conteúdo real do arquivo
                        using (FileStream fs = new FileStream(caminho, FileMode.Open, FileAccess.Read))
                        {
                            await fs.CopyToAsync(stream);
                        }

                        AdicionarLog("Arquivo enviado com sucesso!");
                    }
                    catch (Exception ex)
                    {
                        AdicionarLog($"Erro no arquivo: {ex.Message}");
                    }
                    finally
                    {
                        btnEnviarArquivo.Enabled = true;
                    }
                }
            }
        }
    }

    // Inicializador do Windows Forms
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new FormInspetor());
        }
    }
}