using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OpenAI;
using System.ClientModel;

const string McpEndpoint = "https://localhost:7006/mcp";
const string OllamaEndpoint = "http://localhost:11434/v1";
const string Model = "llama3.2";

var transport = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = new Uri(McpEndpoint)
});
await using McpClient mcp = await McpClient.CreateAsync(transport);
IList<McpClientTool> tools = await mcp.ListToolsAsync();

Console.Write("1 Inspector; 2 Agent; 3 Căutare în documente; 4 Evaluare Proiect (C1, C2, C3) > ");
switch (Console.ReadLine())
{
    case "1": await Inspector(); break;
    case "3": await CautareDocumente(); break;
    case "4": await EvaluareProiect(); break;
    default: await Agent(); break;
}

async Task EvaluareProiect()
{
    var items = JsonSerializer.Deserialize<List<EvalItem>>(
        File.ReadAllText("eval_10.json"),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

    IChatClient baseChat = new OpenAIClient(new ApiKeyCredential("ollama"),
            new OpenAIClientOptions { Endpoint = new Uri(OllamaEndpoint) })
        .GetChatClient(Model)
        .AsIChatClient();

    IChatClient agentChat = new ChatClientBuilder(baseChat)
        .UseFunctionInvocation()
        .Build();

    var sb = new StringBuilder();
    sb.AppendLine("=== REZULTATE EVALUARE PROIECT (Întrebarea 11) ===\n");

    for (int idx = 0; idx < items.Count; idx++)
    {
        var it = items[idx];
        Console.WriteLine($"[{idx + 1}/{items.Count}] Procesez: {it.Question}");
        sb.AppendLine($"--------------------------------------------------");
        sb.AppendLine($"Întrebarea {idx + 1}: {it.Question}");
        sb.AppendLine($"Secțiunea așteptată: {it.Expected}\n");

        // C1: RAG clasic top-3
        var ansC1 = await RunClassicRag(baseChat, it.Question, top: 3);
        sb.AppendLine($"[C1 - Clasic top-3]:\n{ansC1}\n");

        // C2: RAG clasic top-5
        var ansC2 = await RunClassicRag(baseChat, it.Question, top: 5);
        sb.AppendLine($"[C2 - Clasic top-5]:\n{ansC2}\n");

        // C3: RAG agentic
        var ansC3 = await RunAgenticRag(agentChat, tools, it.Question);
        sb.AppendLine($"[C3 - Agentic]:\n{ansC3}\n");
    }

    var outPath = Path.GetFullPath("rezultate_proiect.txt");
    File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
    Console.WriteLine($"\nGATA! Toate răspunsurile au fost salvate în:\n{outPath}");
}

async Task<string> RunClassicRag(IChatClient chat, string question, int top)
{
    CallToolResult r = await mcp.CallToolAsync("search_documents",
        new Dictionary<string, object?> { ["query"] = question, ["source"] = "regulament", ["top"] = top });

    var contextSb = new StringBuilder();
    foreach (var block in r.Content.OfType<TextContentBlock>())
    {
        using var doc = JsonDocument.Parse(block.Text);
        foreach (var hit in doc.RootElement.EnumerateArray())
        {
            contextSb.AppendLine($"- [{Camp(hit, "title").GetString()}]: {Camp(hit, "text").GetString()}");
        }
    }

    List<ChatMessage> msgs =
    [
        new(ChatRole.System,
            "Ești asistentul Bibliotecii FSEGA. Răspunzi în limba română, scurt și precis, " +
            "STRICT pe baza fragmentelor de regulament primite mai jos, menționând secțiunea. " +
            "Dacă fragmentele nu conțin răspunsul, spune clar că regulamentul nu precizează. Nu inventa nimic."),
        new(ChatRole.User, $"Fragmente regulament:\n{contextSb}\n\nÎntrebare: {question}")
    ];

    var resp = await chat.GetResponseAsync(msgs);
    return resp.Text ?? "(fără răspuns)";
}

async Task<string> RunAgenticRag(IChatClient agentChat, IList<McpClientTool> mcpTools, string question)
{
    List<ChatMessage> msgs =
    [
        new(ChatRole.System,
            "Ești asistentul Bibliotecii FSEGA. Răspunzi în limba română, scurt și precis. " +
            "Pentru reguli ale bibliotecii folosește tool-ul search_documents (cu source='regulament') " +
            "și răspunde doar din fragmentele găsite, menționând secțiunea din regulament. " +
            "Dacă fragmentele nu conțin răspunsul, spune că regulamentul nu precizează. Nu inventa nimic."),
        new(ChatRole.User, question)
    ];

    var resp = await agentChat.GetResponseAsync(msgs, new ChatOptions { Tools = [.. mcpTools] });
    var calledTools = resp.Messages
        .SelectMany(m => m.Contents)
        .OfType<FunctionCallContent>()
        .Select(c => $"{c.Name}({string.Join(", ", (c.Arguments ?? new Dictionary<string, object?>()).Select(a => $"{a.Key}={a.Value}"))})")
        .ToList();

    var trace = calledTools.Count > 0 ? $"[Tool-uri: {string.Join(" | ", calledTools)}]\n" : "[Fără tool-uri apelate]\n";
    return trace + (resp.Text ?? "(fără răspuns)");
}

async Task CautareDocumente()
{
    while (true)
    {
        Console.Write("\nÎntrebare (Enter = ieșire): ");
        var query = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(query)) break;
        Console.Write("Sursa (regulament / carte / Enter = ambele): ");
        var source = Console.ReadLine();
        Console.Write("Câte fragmente (1–8, Enter = 3): ");
        int top = int.TryParse(Console.ReadLine(), out var k) ? k : 3;

        CallToolResult result = await mcp.CallToolAsync("search_documents",
            new Dictionary<string, object?> { ["query"] = query, ["source"] = source, ["top"] = top });

        foreach (var block in result.Content.OfType<TextContentBlock>())
        {
            using var doc = JsonDocument.Parse(block.Text);
            int i = 1;
            foreach (var hit in doc.RootElement.EnumerateArray())
            {
                Console.WriteLine($"\n{i++}. [{Camp(hit, "score").GetDouble():F3}] {Camp(hit, "source")} · {Camp(hit, "title")}");
                Console.WriteLine($"   {Camp(hit, "text")}");
            }
        }
    }
}

static JsonElement Camp(JsonElement e, string name) =>
    e.EnumerateObject().First(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value;

async Task Inspector()
{
    foreach (var t in tools)
        Console.WriteLine($"\n== {t.Name}\n{t.Description}");
}

async Task Agent()
{
    IChatClient chat = new ChatClientBuilder(
            new OpenAIClient(new ApiKeyCredential("ollama"),
                             new OpenAIClientOptions { Endpoint = new Uri(OllamaEndpoint) })
                .GetChatClient(Model)
                .AsIChatClient())
        .UseFunctionInvocation()
        .Build();

    List<ChatMessage> messages =
    [
        new(ChatRole.System,
            "Ești asistentul Bibliotecii FSEGA. Răspunzi în limba română. " +
            "Pentru reguli ale bibliotecii folosește search_documents și răspunde doar din fragmentele găsite, menționând secțiunea. " +
            "Dacă fragmentele nu conțin răspunsul, spune că regulamentul nu precizează.")
    ];
    var options = new ChatOptions { Tools = [.. tools] };

    while (true)
    {
        Console.Write("\nTu: ");
        var question = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(question)) break;

        messages.Add(new(ChatRole.User, question));
        ChatResponse response = await chat.GetResponseAsync(messages, options);
        messages.AddMessages(response);
        Console.WriteLine($"Asistent: {response.Text}");
    }
}

record EvalItem(string Question, string? Source, string Expected);