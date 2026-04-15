using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NorbitDbCli
{
    internal static class Program
    {
        private sealed class ConnectionManager
        {
            private readonly string _connectionString;

            public ConnectionManager(string connectionString)
            {
                _connectionString = connectionString;
            }

            public async Task ExecuteWithConnectionAsync(Func<SqlConnection, Task> action)
            {
                await using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync();
                await action(connection);
            }
        }

        private sealed class ClinicDbContext : DbContext
        {
            public DbSet<Patient> Patients { get; set; }
            public DbSet<Diagnosis> Diagnoses { get; set; }
            public DbSet<Disease> Diseases { get; set; }
            public DbSet<Examination> Examinations { get; set; }
            public DbSet<Analysis> Analyses { get; set; }

            public ClinicDbContext(DbContextOptions<ClinicDbContext> options) : base(options) { }

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                // имена таблиц и столбцов в БД заданы в snake_case, поэтому нужно выполнить конвертацию
                foreach (var entity in modelBuilder.Model.GetEntityTypes())
                {
                    // таблицы
                    entity.SetTableName(ToSnakeCase(entity.GetTableName()));

                    // столбцы
                    foreach (var property in entity.GetProperties())
                        property.SetColumnName(ToSnakeCase(property.Name));
                }

                modelBuilder.Entity<Patient>()
                    .HasKey(d => d.PolicyNumber);

                modelBuilder.Entity<Diagnosis>()
                    .Property(d => d.DiagnosisId)
                    .HasDefaultValueSql("NEWID()");

                modelBuilder.Entity<Disease>()
                    .HasKey(d => d.DiseaseCode);

                modelBuilder.Entity<Examination>()
                    .Property(e => e.ExaminationId)
                    .HasDefaultValueSql("NEWID()");

                modelBuilder.Entity<Analysis>()
                    .Property(a => a.AnalysisId)
                    .HasDefaultValueSql("NEWID()");
            }
        }

        private sealed class Patient
        {
            public int PolicyNumber { get; set; }
            public string PatientName { get; set; }
            public string PatientGender { get; set; }
            public DateTime PatientBirthdate { get; set; }
            public string PatientAddress { get; set; }
            public DateTime RegisterDate { get; set; }
        }

        private sealed class Diagnosis
        {
            public Guid DiagnosisId { get; set; }
            public int PolicyNumber { get; set; }
            public string DiseaseCode { get; set; }
            public bool IsRemoved { get; set; }
            public DateTime DateDiagnosing { get; set; }
            public DateTime? DateRemoved { get; set; }
        }

        private sealed class Disease
        {
            public string DiseaseCode { get; set; }
            public string DiseaseName { get; set; }
        }

        private sealed class Examination
        {
            public Guid ExaminationId { get; set; }
            public Guid DiagnosisId { get; set; }
            public int PolicyNumber { get; set; }
            public DateTime ExaminationDate { get; set; }
            public bool IsFollowUp { get; set; }
            public int DiagnosisAction { get; set; }
        }

        private sealed class Analysis
        {
            public Guid AnalysisId { get; set; }
            public int PolicyNumber { get; set; }
            public DateTime AnalysisDate { get; set; }
            public string AnalysisName { get; set; }
            public int? AnalysisResult { get; set; }
        }

        private static async Task Main(string[] args)
        {
            IConfiguration configuration;
            try
            {
                configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка загрузки конфигурации БД: {ex.Message}");
                return;
            }

            var connectionString = configuration.GetConnectionString("ClinicDb");
            if (string.IsNullOrEmpty(connectionString))
            {
                Console.WriteLine("Ошибка: строка подключения не найдена в appsettings.json");
                return;
            }

            var connectionManager = new ConnectionManager(connectionString);

            var efOptions = new DbContextOptionsBuilder<ClinicDbContext>()
                .UseSqlServer(connectionString)
                .Options;

            if (args.Length == 0)
            {
                await RunInteractiveModeAsync(connectionManager, efOptions);
            }
            else
            {
                await ProcessCommandAsync(args, connectionManager, efOptions);
            }
        }

        private static async Task RunInteractiveModeAsync(ConnectionManager connectionManager,
            DbContextOptions<ClinicDbContext> efOptions)
        {
            Console.WriteLine("Интерактивный режим ввода команд (введите 'exit' для выхода)");

            while (true)
            {
                Console.Write("> ");
                var line = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (line.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                try
                {
                    // в интерактивном режиме приходится вручную разбирать переданные значения,
                    // расценивая пробелы внутри кавычек буквально, а вне кавычек - как разделители аргументов
                    var arguments = ParseCommandLineToArgs(line);
                    await ProcessCommandAsync(arguments, connectionManager, efOptions);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка: {ex.Message}");
                }

                Console.WriteLine();
            }
        }

        private static string[] ParseCommandLineToArgs(string input)
        {
            var args = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;
            char quoteChar = '\0';

            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];

                if (!inQuotes && (c == '"' || c == '\''))
                { // открывающая кавычка
                    inQuotes = true;
                    quoteChar = c;
                }
                else if (inQuotes && c == quoteChar)
                { // закрывающая кавычка
                    inQuotes = false;
                    quoteChar = '\0';
                }
                else if (!inQuotes && char.IsWhiteSpace(c))
                { // разделитель аргументов
                    if (current.Length > 0)
                    {
                        args.Add(current.ToString());
                        current.Clear();
                    }
                }
                else
                    current.Append(c);
            }

            if (current.Length > 0)
                args.Add(current.ToString());

            return args.ToArray();
        }

        private static async Task ProcessCommandAsync(string[] args,
            ConnectionManager connectionManager, DbContextOptions<ClinicDbContext> efOptions)
        {
            if (args.Length == 0)
            {
                ShowHelp();
                return;
            }

            string command = args[0].ToLowerInvariant();
            var parameters = ParseArguments(args.Skip(1).ToArray());

            if (command.StartsWith("--add-to-"))
            {
                string table = command.Substring(9);
                await HandleAddAsync(table, parameters, connectionManager, efOptions);
            }
            else if (command.StartsWith("--get-from-"))
            {
                string table = command.Substring(11);
                await HandleGetAsync(table, args[1], connectionManager);
            }
            else if (command.StartsWith("--delete-from-"))
            {
                string table = command.Substring(14);
                await HandleDeleteAsync(table, args[1], connectionManager);
            }
            else if (command.StartsWith("--update-"))
            {
                string table = command.Substring(9);
                await HandleUpdateAsync(table, parameters, connectionManager);
            }
            else if (command.StartsWith("--help"))
                ShowHelp();
            else
                Console.WriteLine($"Неизвестная команда '{command}'. Используйте --help для справки");
        }

        private static Dictionary<string, string> ParseArguments(string[] args)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith("--"))
                {
                    int eqIndex = args[i].IndexOf('=');
                    if (eqIndex > 0)
                    {
                        // --key=value
                        string key = args[i].Substring(2, eqIndex - 2);
                        string value = args[i].Substring(eqIndex + 1);
                        dict[key] = value;
                    }
                    else
                    {
                        // --key value
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                        {
                            string key = args[i].Substring(2);
                            string value = args[i + 1];
                            dict[key] = value;
                            i++;
                        }
                    }
                }
            }
            return dict;
        }

        private static string ToSnakeCase(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            var sb = new StringBuilder();
            sb.Append(char.ToLowerInvariant(input[0]));

            for (int i = 1; i < input.Length; i++)
            {
                if (char.IsUpper(input[i]))
                {
                    sb.Append('_');
                    sb.Append(char.ToLowerInvariant(input[i]));
                }
                else
                {
                    sb.Append(input[i]);
                }
            }

            return sb.ToString();
        }

        private static async Task HandleAddAsync(string table, Dictionary<string, string> fields,
            ConnectionManager connectionManager, DbContextOptions<ClinicDbContext> efOptions)
        {
            string dbTableName = table.ToLowerInvariant();
             
            if (dbTableName == "examinations")
            {
                await AddExaminationWithEfAsync(fields, efOptions);
                return;
            }

            if (dbTableName == "diagnoses")
                throw new InvalidOperationException("Таблица diagnoses только для чтения");

            GetPrimaryKeyColumn(dbTableName); // проверка, что такая таблица существует

            string sql = BuildInsertSql(dbTableName, fields);
            await connectionManager.ExecuteWithConnectionAsync(async conn =>
            {
                await using var cmd = new SqlCommand(sql, conn);
                foreach (var kv in fields)
                {
                    cmd.Parameters.Add("@" + kv.Key, GetSqlDbType(dbTableName, kv.Key)).Value =
                        ConvertValue(kv.Value, GetSqlDbType(dbTableName, kv.Key));
                }

                int rows = await cmd.ExecuteNonQueryAsync();
                Console.WriteLine($"Добавлено записей: {rows}");
            });
        }

        private static async Task AddExaminationWithEfAsync(Dictionary<string, string> fields, DbContextOptions<ClinicDbContext> efOptions)
        {
            try
            {
                await using var db = new ClinicDbContext(efOptions);
                var examin = new Examination
                {
                    ExaminationId = Guid.NewGuid(),
                    ExaminationDate = DateTime.Parse(fields["examination_date"]),
                    IsFollowUp = bool.Parse(fields["is_follow_up"]),
                    PolicyNumber = int.Parse(fields["policy_number"]),
                    DiagnosisAction = int.Parse(fields["diagnosis_action"])
                };

                if (!examin.IsFollowUp)
                {
                    var diagnosis = new Diagnosis
                    {
                        DiagnosisId = Guid.NewGuid(),
                        PolicyNumber = examin.PolicyNumber,
                        DiseaseCode = fields["disease_code"],
                        IsRemoved = false,
                        DateDiagnosing = examin.ExaminationDate,
                        DateRemoved = null
                    };
                    db.Diagnoses.Add(diagnosis);
                    examin.DiagnosisId = diagnosis.DiagnosisId;
                }
                else
                {
                    if (!fields.ContainsKey("diagnosis_id"))
                        throw new ArgumentException("Для повторного приёма необходим diagnosis_id");

                    examin.DiagnosisId = Guid.Parse(fields["diagnosis_id"]);
                    if (examin.DiagnosisAction == -1)
                    {
                        var diag = await db.Diagnoses.FindAsync(examin.DiagnosisId);
                        if (diag != null)
                        {
                            diag.IsRemoved = true;
                            diag.DateRemoved = examin.ExaminationDate;
                        }
                    }
                }

                db.Examinations.Add(examin);
                int rows = await db.SaveChangesAsync();
                Console.WriteLine($"Добавлен осмотр (затронуто записей: {rows})");
            }
            catch (DbUpdateException ex)
            {
                var errorMessage = new StringBuilder();
                errorMessage.AppendLine($"Ошибка сохранения: {ex.Message}");

                if (ex.InnerException != null) // вывод деталей внутреннего исключения
                    errorMessage.AppendLine($"Inner exception: {ex.InnerException.Message}");

                throw new Exception(errorMessage.ToString());
            }
        }

        private static async Task HandleGetAsync(string table, string idValue, ConnectionManager connectionManager)
        {
            string dbTableName = table.ToLowerInvariant();

            string pkColumn = GetPrimaryKeyColumn(dbTableName);
            string sql = $"SELECT * FROM dbo.{dbTableName} WHERE {pkColumn} = @id";

            await connectionManager.ExecuteWithConnectionAsync(async conn =>
            {
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@id", GetSqlDbType(dbTableName, pkColumn)).Value =
                    ConvertValue(idValue, GetSqlDbType(dbTableName, pkColumn));
                await using var reader = await cmd.ExecuteReaderAsync();
                if (reader.HasRows)
                {
                    while (await reader.ReadAsync())
                    {
                        PrintRecord(reader);
                    }
                }
                else
                    Console.WriteLine("Запись не найдена");
            });
        }

        private static async Task HandleDeleteAsync(string table, string idValue, ConnectionManager connectionManager)
        {
            string dbTableName = table.ToLowerInvariant();

            if (dbTableName == "diagnoses")
                throw new InvalidOperationException("Таблица diagnoses только для чтения");

            string pkColumn = GetPrimaryKeyColumn(dbTableName);
            string sql = $"DELETE FROM dbo.{dbTableName} WHERE {pkColumn} = @id";

            await connectionManager.ExecuteWithConnectionAsync(async conn =>
            {
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@id", GetSqlDbType(dbTableName, pkColumn)).Value =
                    ConvertValue(idValue, GetSqlDbType(dbTableName, pkColumn));
                int rows = await cmd.ExecuteNonQueryAsync();
                Console.WriteLine($"Удалено записей: {rows}");
            });
        }

        private static async Task HandleUpdateAsync(string table, Dictionary<string, string> fields, ConnectionManager connectionManager)
        {
            string dbTableName = table.ToLowerInvariant();

            if (dbTableName == "diagnoses")
                throw new InvalidOperationException("Таблица diagnoses только для чтения");

            string pkColumn = GetPrimaryKeyColumn(dbTableName);
            if (!fields.ContainsKey(pkColumn))
            {
                throw new ArgumentException($"Не указан первичный ключ {pkColumn}");
            }

            object pkValue = ConvertValue(fields[pkColumn], GetSqlDbType(dbTableName, pkColumn));
            fields.Remove(pkColumn);

            var setClauses = new List<string>();
            var parameters = new List<SqlParameter>();

            foreach (var kv in fields)
            {
                string paramName = "@" + kv.Key;
                setClauses.Add($"{kv.Key} = {paramName}");
                parameters.Add(new SqlParameter(paramName, ConvertValue(kv.Value, GetSqlDbType(dbTableName, kv.Key))));
            }

            string sql = $"UPDATE dbo.{dbTableName} SET {string.Join(", ", setClauses)} WHERE {pkColumn} = @pk";
            parameters.Add(new SqlParameter("@pk", pkValue));

            await connectionManager.ExecuteWithConnectionAsync(async conn =>
            {
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddRange(parameters.ToArray());
                int rows = await cmd.ExecuteNonQueryAsync();
                Console.WriteLine($"Обновлено записей: {rows}");
            });
        }

        private static string GetPrimaryKeyColumn(string table)
        {
            return table.ToLower() switch
            {
                "patients" => "policy_number",
                "diagnoses" => "diagnosis_id",
                "diseases" => "disease_code",
                "examinations" => "examination_id",
                "analyses" => "analysis_id",
                _ => throw new NotSupportedException($"Неизвестная таблица {table}")
            };
        }

        private static SqlDbType GetSqlDbType(string table, string column)
        {
            if (column.Contains("date") || column == "register_date" || column == "patient_birthdate" || column == "date_removed")
                return SqlDbType.Date;

            if (column.Contains("policy_number") || column.Contains("result") || column.Contains("action"))
                return SqlDbType.Int;

            if (column.StartsWith("is_") || column == "is_removed" || column == "is_follow_up")
                return SqlDbType.Bit;

            if (column.EndsWith("_id"))
                return SqlDbType.UniqueIdentifier;

            return SqlDbType.NVarChar;
        }

        private static object ConvertValue(string value, SqlDbType type)
        {
            return type switch
            {
                SqlDbType.Int => int.Parse(value),
                SqlDbType.Bit => bool.Parse(value),
                SqlDbType.Date => DateTime.Parse(value),
                SqlDbType.UniqueIdentifier => Guid.Parse(value),
                _ => value
            };
        }

        private static string BuildInsertSql(string table, Dictionary<string, string> fields)
        {
            var columns = string.Join(", ", fields.Keys);
            var paramNames = string.Join(", ", fields.Keys.Select(k => "@" + k));
            return $"INSERT INTO dbo.{table} ({columns}) VALUES ({paramNames})";
        }

        private static void PrintRecord(SqlDataReader reader)
        {
            var line = new StringBuilder();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (i > 0)
                {
                    line.Append('\t');
                }
                line.Append(reader.GetValue(i)?.ToString() ?? "NULL");
            }
            Console.WriteLine(line.ToString());
        }

        private static void ShowHelp()
        {
            Console.WriteLine(@"Использование:
  --add-to-{table} --field1 value1 --field2=value2 ...
  --get-from-{table} <primary_key>
  --delete-from-{table} <primary_key>
  --update-{table} --field1 value1 ... (должен быть указан первичный ключ)

Таблицы: patients, diagnoses, diseases, examinations, analyses
(таблица diagnoses только для чтения, данные добавляются автоматически через осмотры)

Примеры:
  --add-to-patients --policy_number=1111 --patient_name=Иванов --patient_birthdate=2001-04-01 --patient_gender=М --patient_address=Курск
  --get-from-patients 1001
  --delete-from-analyses C6E0E090-47B4-4A46-9B4B-14DC9CDA9361
  --update-patients --policy_number=1000 --patient_address=Новый адрес

  --add-to-examinations --examination_date=2026-04-14 --is_follow_up=false --policy_number=1001 --disease_code=M21.2 --diagnosis_action=1
  --add-to-examinations --examination_date=2026-04-14 --is_follow_up=true --diagnosis_id=... --policy_number=1001 --diagnosis_action=-1
");
        }
    }
}