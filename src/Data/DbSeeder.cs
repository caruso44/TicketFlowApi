using System.Globalization;
using System.Text;
using Bogus;
using Microsoft.EntityFrameworkCore;
using TicketAPI.Model;

namespace TicketAPI.Data;

// Popula o banco com dados falsos para desenvolvimento.
// Uso: docker compose run --rm api --seed
public static class DbSeeder
{
    const int TotalOrganizations = 15;
    const int UsersPerOrganization = 20;
    const int TotalTickets = 2000;
    const int MaxMessagesPerTicket = 10;

    static readonly string[] Statuses = ["Open", "InProgress", "Closed"];
    static readonly float[] StatusWeights = [0.3f, 0.25f, 0.45f];

    static readonly Dictionary<string, string[]> TitlesBySubject = new()
    {
        ["Login"] =
        [
            "Não consigo acessar minha conta",
            "Senha não é aceita",
            "Conta bloqueada após várias tentativas",
            "Erro ao fazer login pelo celular",
            "Link de redefinição de senha expirado",
        ],
        ["Pagamento"] =
        [
            "Cobrança em duplicidade",
            "Boleto não foi gerado",
            "Pagamento aprovado mas pedido pendente",
            "Erro ao cadastrar cartão",
            "Solicitação de estorno",
        ],
        ["Relatórios"] =
        [
            "Relatório mensal com valores errados",
            "Exportação para Excel não funciona",
            "Relatório demora muito para carregar",
            "Filtro por data não aplica",
        ],
        ["Integração"] =
        [
            "Webhook não está sendo disparado",
            "Erro 401 na API de integração",
            "Sincronização com ERP parou",
            "Token de acesso expira muito rápido",
        ],
        ["Desempenho"] =
        [
            "Sistema lento no horário de pico",
            "Tela de pedidos travando",
            "Timeout ao salvar formulário",
        ],
        ["Cadastro"] =
        [
            "Não consigo alterar meu e-mail",
            "Campo CPF não aceita o número",
            "Preciso adicionar novos usuários",
            "Erro ao atualizar endereço",
        ],
    };

    static readonly string[] CustomerMessages =
    [
        "Olá, estou com esse problema desde ontem.",
        "Já tentei limpar o cache e não resolveu.",
        "Segue o print do erro em anexo.",
        "Isso está impactando toda a equipe.",
        "Alguma previsão de solução?",
        "Testei de novo agora e continua acontecendo.",
        "Obrigado, funcionou!",
        "Ainda não consegui resolver, podem verificar?",
    ];

    static readonly string[] SupportMessages =
    [
        "Olá! Obrigado pelo contato, vamos verificar.",
        "Conseguimos reproduzir o problema, já encaminhei para o time técnico.",
        "Pode me informar o navegador e a versão que está usando?",
        "Aplicamos uma correção, pode testar novamente?",
        "Verificamos sua conta e está tudo normalizado.",
        "Estamos acompanhando, retornamos em breve.",
        "Vou encerrar o chamado, qualquer coisa é só reabrir.",
    ];

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Organizations.AnyAsync())
        {
            Console.WriteLine("O banco já tem dados; seed ignorado.");
            Console.WriteLine("Para recomeçar do zero: docker compose down -v");
            return;
        }

        Randomizer.Seed = new Random(42);   // mesma semente = mesmos dados a cada execução
        var faker = new Faker("pt_BR");
        var now = DateTime.UtcNow;

        // ── Organizações ──
        var organizations = Enumerable.Range(0, TotalOrganizations)
            .Select(_ => new Organization
            {
                Name = faker.Company.CompanyName(),
                CreatedAt = Between(faker, now.AddYears(-2), now.AddYears(-1)),
            })
            .ToList();

        db.Organizations.AddRange(organizations);
        await db.SaveChangesAsync();     // preenche os Ids, necessários para os usuários

        // ── Usuários ──
        var users = new List<User>();
        foreach (var org in organizations)
        {
            var domain = Slug(org.Name) + ".com.br";
            for (var i = 0; i < UsersPerOrganization; i++)
            {
                var first = faker.Name.FirstName();
                var last = faker.Name.LastName();
                users.Add(new User
                {
                    Name = $"{first} {last}",
                    Email = $"{Slug(first)}.{Slug(last)}{users.Count}@{domain}",
                    OrganizationId = org.Id,
                    CreatedAt = Between(faker, org.CreatedAt, now.AddMonths(-6)),
                });
            }
        }

        db.Users.AddRange(users);
        await db.SaveChangesAsync();

        // ── Tickets ──
        var tickets = new List<Ticket>();
        for (var i = 0; i < TotalTickets; i++)
        {
            var owner = faker.PickRandom(users);
            var subject = faker.PickRandom(TitlesBySubject.Keys.ToList());
            var status = faker.Random.WeightedRandom(Statuses, StatusWeights);
            var createdAt = Between(faker, now.AddDays(-180), now.AddHours(-1));

            var ticket = new Ticket
            {
                Title = faker.PickRandom(TitlesBySubject[subject]),
                Subject = subject,
                Status = status,
                UserId = owner.Id,
                CreatedAt = createdAt,
            };

            if (status == "Closed")
            {
                var finishedAt = Min(createdAt.AddHours(faker.Random.Int(1, 240)), now);
                ticket.FinishedAt = finishedAt;
                ticket.UpdatedAt = finishedAt;
            }
            else if (status == "InProgress")
            {
                ticket.UpdatedAt = Between(faker, createdAt, now);
            }

            tickets.Add(ticket);
        }

        db.Tickets.AddRange(tickets);
        await db.SaveChangesAsync();

        // ── Mensagens ──
        // Conversa alternando entre quem abriu o ticket e um atendente.
        var messages = new List<Message>();
        foreach (var ticket in tickets)
        {
            var support = faker.PickRandom(users.Where(u => u.Id != ticket.UserId).Take(50).ToList());
            var end = ticket.FinishedAt ?? ticket.UpdatedAt ?? now;
            var count = faker.Random.Int(1, MaxMessagesPerTicket);

            var dates = Enumerable.Range(0, count)
                .Select(_ => Between(faker, ticket.CreatedAt, end))
                .Order()
                .ToList();

            for (var i = 0; i < count; i++)
            {
                var fromCustomer = i % 2 == 0;
                messages.Add(new Message
                {
                    TicketId = ticket.Id,
                    AuthorId = fromCustomer ? ticket.UserId : support.Id,
                    Content = faker.PickRandom(fromCustomer ? CustomerMessages : SupportMessages),
                    SentAt = dates[i],
                });
            }
        }

        db.Messages.AddRange(messages);
        await db.SaveChangesAsync();

        Console.WriteLine(
            $"Seed concluído: {organizations.Count} organizações, {users.Count} usuários, " +
            $"{tickets.Count} tickets, {messages.Count} mensagens.");
    }

    // Data aleatória entre start e end, sempre em UTC (o Postgres exige para timestamptz).
    static DateTime Between(Faker faker, DateTime start, DateTime end)
    {
        if (end <= start) return DateTime.SpecifyKind(start, DateTimeKind.Utc);
        var ticks = faker.Random.Long(0, (end - start).Ticks);
        return DateTime.SpecifyKind(start.AddTicks(ticks), DateTimeKind.Utc);
    }

    static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    // "José da Silva & Cia" -> "josedasilvacia"
    static string Slug(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
