using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.VisualBasic.FileIO;

namespace Ibms
{
    public sealed class Row
    {
        public string sigla834 { get; set; }
        public string ibm { get; set; }
        public string ciaAerea { get; set; }
    }

    public sealed class Workspace
    {
        public bool remoteKnown { get; set; }
        public string remoteSha { get; set; }
        public string data { get; set; }
    }

    internal sealed class IbmData
    {
        public static readonly string[] Categories = { "internacional", "nacional", "executiva" };
        public static readonly string[] Headings = { "Internacional", "Nacional", "Executiva" };
        public readonly List<Row>[] Tables = { new List<Row>(), new List<Row>(), new List<Row>() };
        public int Count { get { return Tables.Sum(table => table.Count); } }

        public string Accounting()
        {
            return string.Join(" · ", Tables.Select((table, index) => Headings[index] + " " + table.Count));
        }

        public static IbmData Parse(string json, bool published)
        {
            var input = Json().DeserializeObject(json.TrimStart('\uFEFF')) as Dictionary<string, object>;
            if (input == null || (published && (!input.ContainsKey("schemaVersion") || !Equals(input["schemaVersion"], 1))))
                throw new InvalidDataException("O arquivo não está no formato da base de IBMs.");

            var data = new IbmData();
            for (int i = 0; i < Categories.Length; i++)
            {
                object rawTable;
                if (!input.TryGetValue(Categories[i], out rawTable) && i == 2 && !published) continue;
                var table = rawTable as object[];
                if (table == null) throw new InvalidDataException("Tabela inválida: " + Headings[i]);

                foreach (var item in table)
                {
                    var fields = item as Dictionary<string, object>;
                    var legacy = published ? null : item as object[];
                    if (fields != null)
                    {
                        data.Add(i, Field(fields, "sigla834", published),
                            Field(fields, "ibm", published), Field(fields, "ciaAerea", published));
                    }
                    else if (legacy != null && legacy.Length == 3)
                    {
                        data.Add(i, Value(legacy[0], false), Value(legacy[1], false), Value(legacy[2], false));
                    }
                    else
                    {
                        throw new InvalidDataException("Linha inválida na tabela " + Headings[i] + ".");
                    }
                }
            }
            return data;
        }

        private static string Field(Dictionary<string, object> fields, string name, bool strict)
        {
            object value;
            if (!fields.TryGetValue(name, out value))
                throw new InvalidDataException("Coluna ausente: " + name);
            return Value(value, strict);
        }

        private static string Value(object value, bool strict)
        {
            if (value is string) return (string)value;
            if (!strict && value == null) return "";
            if (!strict && (value is int || value is long || value is decimal || value is double))
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            throw new InvalidDataException("Uma coluna contém um valor inválido.");
        }

        public void Add(int category, string sigla, string ibm, string company)
        {
            var row = new Row { sigla834 = sigla.Trim(), ibm = ibm.Trim(), ciaAerea = company.Trim() };
            if (row.sigla834.Length + row.ibm.Length + row.ciaAerea.Length > 0)
                Tables[category].Add(row);
        }

        public static IbmData ReadCsv(string path, int selectedCategory)
        {
            foreach (var separator in new[] { ";", ",", "\t" })
            {
                try
                {
                    using (var parser = new TextFieldParser(path, Encoding.UTF8, true))
                    {
                        parser.SetDelimiters(separator);
                        parser.HasFieldsEnclosedInQuotes = true;
                        var header = parser.ReadFields();
                        if (header == null) continue;
                        var names = header.Select(Header).ToArray();
                        int acronym = Array.FindIndex(names, name => name == "sigla834" || name == "sigla");
                        int ibm = Array.IndexOf(names, "ibm");
                        int company = Array.FindIndex(names, name => name == "ciaaerea" || name == "companhiaaerea" || name == "empresa");
                        int category = Array.FindIndex(names, name => name == "categoria" || name == "tabela");
                        if (acronym < 0 || ibm < 0 || company < 0) continue;

                        var data = new IbmData();
                        while (!parser.EndOfData)
                        {
                            var values = parser.ReadFields();
                            if (values == null || values.All(string.IsNullOrWhiteSpace)) continue;
                            if (values.Length != header.Length)
                                throw new InvalidDataException("Uma linha do CSV tem um número diferente de colunas.");
                            int table = category < 0 ? selectedCategory : Array.IndexOf(Categories, Header(values[category]));
                            if (table < 0)
                                throw new InvalidDataException("Categoria desconhecida no CSV: " + values[category]);
                            data.Add(table, values[acronym], values[ibm], values[company]);
                        }
                        return data;
                    }
                }
                catch (MalformedLineException)
                {
                    // O delimitador real pode estar depois de um campo entre aspas.
                }
            }
            throw new InvalidDataException("Use CSV UTF-8 com as colunas SIGLA 834, IBM e CIA AÉREA. A coluna Categoria é opcional.");
        }

        private static string Header(string text)
        {
            var normalized = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            return new string(normalized.Where(character => char.IsLetterOrDigit(character)).ToArray());
        }

        public void Merge(IbmData other)
        {
            for (int i = 0; i < Tables.Length; i++)
            {
                var known = new HashSet<string>(Tables[i].Select(Key), StringComparer.OrdinalIgnoreCase);
                foreach (var row in other.Tables[i])
                    if (known.Add(Key(row))) Tables[i].Add(row);
            }
        }

        private static string Key(Row row)
        {
            return Json().Serialize(new[] { row.sigla834, row.ibm, row.ciaAerea });
        }

        public string ToJson()
        {
            var serializer = Json();
            var tables = Tables.Select((table, index) =>
                "  \"" + Categories[index] + "\": [" + (table.Count == 0 ? "" :
                    "\n" + string.Join(",\n", table.Select(row => "    " + serializer.Serialize(row))) + "\n  ") + "]");
            return "{\n  \"schemaVersion\": 1,\n" + string.Join(",\n", tables) + "\n}\n";
        }

        public static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024, RecursionLimit = 32 };
        }
    }

    internal sealed class LocalStore
    {
        private readonly string directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IBMs", "Admin");
        private string FileName { get { return Path.Combine(directory, "rascunho.json"); } }

        public FileStream OpenLock()
        {
            Directory.CreateDirectory(directory);
            return File.Open(Path.Combine(directory, "editor.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        }

        public Workspace Load()
        {
            if (!File.Exists(FileName))
            {
                var assembly = typeof(LocalStore).Assembly;
                using (var data = assembly.GetManifestResourceStream("Ibms.seed.json"))
                using (var sha = assembly.GetManifestResourceStream("Ibms.seed.sha"))
                {
                    if (data == null || sha == null) return new Workspace { data = new IbmData().ToJson() };
                    using (var rows = new StreamReader(data, Encoding.UTF8))
                    using (var revision = new StreamReader(sha, Encoding.UTF8))
                    {
                        return new Workspace
                        {
                            data = IbmData.Parse(rows.ReadToEnd(), true).ToJson(),
                            remoteKnown = true,
                            remoteSha = revision.ReadToEnd().Trim()
                        };
                    }
                }
            }
            var workspace = IbmData.Json().Deserialize<Workspace>(File.ReadAllText(FileName, Encoding.UTF8));
            if (workspace == null || string.IsNullOrEmpty(workspace.data))
                throw new InvalidDataException("O rascunho local não pode ser lido. Confira a pasta de backups.");
            return workspace;
        }

        public void Save(Workspace workspace)
        {
            string temporary = Path.Combine(directory, Path.GetRandomFileName());
            try
            {
                File.WriteAllText(temporary, IbmData.Json().Serialize(workspace), new UTF8Encoding(false));
                if (File.Exists(FileName))
                {
                    string backup = Path.Combine(directory, "rascunho.anterior.json");
                    File.Replace(temporary, FileName, backup);
                }
                else
                {
                    File.Move(temporary, FileName);
                }
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
