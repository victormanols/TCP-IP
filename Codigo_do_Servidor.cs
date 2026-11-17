using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ServidorSecretaria
{
    class Program
    {
        static async Task Main(string[] args)
        {
            int porta = 5000;
            TcpListener listener = new TcpListener(IPAddress.Any, porta);
            listener.Start();
            
            Console.WriteLine("=====================================================");
            Console.WriteLine($"[SECRETARIA] Servidor Central Iniciado na porta {porta}");
            Console.WriteLine("=====================================================\n");

            // Cria a pasta para salvar as evidências caso não exista
            Directory.CreateDirectory("Evidencias_Recebidas");

            while (true)
            {
                // Aguarda novos inspetores sem travar o servidor
                TcpClient cliente = await listener.AcceptTcpClientAsync();
                string ipCliente = ((IPEndPoint)cliente.Client.RemoteEndPoint).Address.ToString();
                Console.WriteLine($"[SISTEMA] Novo inspetor conectado pelo IP: {ipCliente}");
                
                // Abre uma "thread" separada para atender este inspetor
                _ = Task.Run(() => AtenderInspetor(cliente));
            }
        }

        static async Task AtenderInspetor(TcpClient cliente)
        {
            using (cliente)
            using (NetworkStream stream = cliente.GetStream())
            {
                try
                {
                    while (true)
                    {
                        // 1. Lê o primeiro byte para saber se é TEXTO (0x01) ou ARQUIVO (0x02)
                        byte[] tipoDado = await LerExatamenteAsync(stream, 1);
                        if (tipoDado == null) break; // Inspetor desconectou

                        if (tipoDado[0] == 0x01) // TRATAMENTO DE TEXTO
                        {
                            // Lê o tamanho da mensagem (4 bytes)
                            byte[] lenMsgBytes = await LerExatamenteAsync(stream, 4);
                            int tamanhoMsg = BitConverter.ToInt32(lenMsgBytes, 0);

                            // Lê a mensagem em si
                            byte[] msgBytes = await LerExatamenteAsync(stream, tamanhoMsg);
                            string mensagem = Encoding.UTF8.GetString(msgBytes);

                            Console.WriteLine($"[ALERTA RECEBIDO] {mensagem}");
                        }
                        else if (tipoDado[0] == 0x02) // TRATAMENTO DE ARQUIVO
                        {
                            Console.WriteLine("[SISTEMA] Recebendo evidência de poluição...");

                            // Lê o tamanho do nome do arquivo
                            byte[] lenNomeBytes = await LerExatamenteAsync(stream, 4);
                            int tamanhoNome = BitConverter.ToInt32(lenNomeBytes, 0);

                            // Lê o nome do arquivo
                            byte[] nomeBytes = await LerExatamenteAsync(stream, tamanhoNome);
                            string nomeArquivo = Encoding.UTF8.GetString(nomeBytes);

                            // Lê o tamanho total do arquivo
                            byte[] lenArquivoBytes = await LerExatamenteAsync(stream, 8);
                            long tamanhoTotalArquivo = BitConverter.ToInt64(lenArquivoBytes, 0);

                            // Salva o arquivo no disco
                            string caminhoSalvar = Path.Combine("Evidencias_Recebidas", nomeArquivo);
                            using (FileStream fs = new FileStream(caminhoSalvar, FileMode.Create, FileAccess.Write))
                            {
                                await CopiarBytesExatosAsync(stream, fs, tamanhoTotalArquivo);
                            }

                            Console.WriteLine($"[ARQUIVO SALVO] {nomeArquivo} ({tamanhoTotalArquivo} bytes)");
                        }
                    }
                }
                catch (Exception)
                {
                    Console.WriteLine("[AVISO] Um inspetor perdeu a conexão.");
                }
            }
        }

        // --- FUNÇÕES DE CONTROLE DE REDE ---

        // Garante a leitura exata dos bytes (O TCP pode fragmentar pacotes)
        static async Task<byte[]> LerExatamenteAsync(NetworkStream stream, int tamanho)
        {
            byte[] buffer = new byte[tamanho];
            int lidoTotal = 0;
            while (lidoTotal < tamanho)
            {
                int lidosAgora = await stream.ReadAsync(buffer, lidoTotal, tamanho - lidoTotal);
                if (lidosAgora == 0) return null; 
                lidoTotal += lidosAgora;
            }
            return buffer;
        }

        // Transfere blocos do arquivo da rede direto para o disco rígido
        static async Task CopiarBytesExatosAsync(NetworkStream origem, FileStream destino, long totalBytes)
        {
            byte[] buffer = new byte[81920]; // Buffer de 80KB
            long bytesRestantes = totalBytes;

            while (bytesRestantes > 0)
            {
                int bytesParaLer = (int)Math.Min(buffer.Length, bytesRestantes);
                int lidosAgora = await origem.ReadAsync(buffer, 0, bytesParaLer);
                if (lidosAgora == 0) throw new Exception("Conexão caiu durante a transferência.");
                
                await destino.WriteAsync(buffer, 0, lidosAgora);
                bytesRestantes -= lidosAgora;
            }
        }
    }
}