using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Ibms
{
    internal sealed class RemoteData
    {
        public string Sha;
        public string Json;
    }

    internal sealed class GitHub : IDisposable
    {
        private readonly HttpClient client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        private const string Contents = "https://api.github.com/repos/RaizenAgua/IBMs/contents/";
        private const string DataPath = "ibms.json";

        public GitHub(string token)
        {
            client.Timeout = TimeSpan.FromSeconds(25);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("IBMs-Admin/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
            client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
            if (token != null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        public async Task<RemoteData> ReadAsync()
        {
            using (var response = await client.GetAsync(Contents + DataPath + "?ref=main"))
            {
                if (response.StatusCode == HttpStatusCode.NotFound) return new RemoteData();
                var result = await ReadResponseAsync(response);
                return new RemoteData
                {
                    Sha = (string)result["sha"],
                    Json = Encoding.UTF8.GetString(Convert.FromBase64String((string)result["content"]))
                };
            }
        }

        public async Task<string> PublishAsync(string json, string expectedSha)
        {
            var current = await ReadAsync();
            if (current.Json != null && IbmData.Parse(current.Json, true).ToJson() == json) return current.Sha;
            if (current.Sha != expectedSha)
                throw new InvalidOperationException("A base publicada mudou. Exporte seu rascunho e use Baixar do GitHub antes de reaplicar as alterações.");

            if (current.Sha == null)
                throw new InvalidOperationException("A publicação inicial ainda precisa ser concluída. Importe e salve a base localmente enquanto isso.");

            var payload = new Dictionary<string, object>
            {
                { "message", "Atualizar cadastro de companhias e IBMs" },
                { "branch", "main" },
                { "content", Convert.ToBase64String(Encoding.UTF8.GetBytes(json)) },
                { "sha", expectedSha }
            };
            using (var body = new StringContent(IbmData.Json().Serialize(payload), Encoding.UTF8, "application/json"))
            using (var response = await client.PutAsync(Contents + DataPath, body))
            {
                var result = await ReadResponseAsync(response);
                var content = (Dictionary<string, object>)result["content"];
                return (string)content["sha"];
            }
        }

        private static async Task<Dictionary<string, object>> ReadResponseAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                if (status == 401 || status == 403)
                    throw new InvalidOperationException("O GitHub recusou o acesso. Confira o token e as permissões de escrita no repositório RaizenAgua/IBMs.");
                if (status == 409 || status == 422)
                    throw new InvalidOperationException("O GitHub recusou a gravação. Baixe a versão publicada e confira se houve atualização de outra pessoa.");
                throw new InvalidOperationException("Falha na conexão com o GitHub (HTTP " + status + ").");
            }
            var payload = IbmData.Json().DeserializeObject(await response.Content.ReadAsStringAsync()) as Dictionary<string, object>;
            if (payload == null) throw new InvalidDataException("Resposta inválida do GitHub.");
            return payload;
        }

        public void Dispose()
        {
            client.Dispose();
        }
    }
}
