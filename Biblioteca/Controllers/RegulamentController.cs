using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace Biblioteca.Controllers
{
    public class RegulamentController : Controller
    {
        private readonly DocumentIndex _index;
        private readonly IHttpClientFactory _httpClientFactory;

        public RegulamentController(DocumentIndex index, IHttpClientFactory httpClientFactory)
        {
            _index = index;
            _httpClientFactory = httpClientFactory;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(string intrebare, CancellationToken ct)
        {
            ViewBag.Intrebare = intrebare;

            if (string.IsNullOrWhiteSpace(intrebare))
            {
                ViewBag.Eroare = "Te rog introdu o întrebare.";
                return View();
            }

            // 1. Căutare în regulamentul bibliotecii (top 4 fragmente)
            var fragmente = await _index.SearchAsync(intrebare, 4, "regulament", ct);
            ViewBag.Fragmente = fragmente;

            if (fragmente == null || fragmente.Count == 0)
            {
                ViewBag.Raspuns = "Nu am găsit informații relevante în regulamentul bibliotecii.";
                return View();
            }

            // 2. Construire context + prompt pentru Ollama (llama3.2)
            var contextBuilder = new StringBuilder();
            foreach (var f in fragmente)
            {
                contextBuilder.AppendLine($"--- Sursa: {f.Title} (scor {f.Score}) ---");
                contextBuilder.AppendLine(f.Text);
                contextBuilder.AppendLine();
            }

            var prompt = $@"Ești asistentul bibliotecii. Răspunde scurt, clar și în limba română la întrebarea utilizatorului, bazându-te EXCLUSIV pe fragmentele din regulamentul de mai jos. Dacă răspunsul nu se află în text, spune că regulamentul nu menționează acest lucru.

FRAGMENTE REGULAMENT:
{contextBuilder}

ÎNTREBARE: {intrebare}
RĂSPUNS:";

            try
            {
                var client = _httpClientFactory.CreateClient();
                var payload = new
                {
                    model = "llama3.2",
                    prompt = prompt,
                    stream = false
                };

                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await client.PostAsync("http://localhost:11434/api/generate", content, ct);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(json);
                ViewBag.Raspuns = doc.RootElement.GetProperty("response").GetString();
            }
            catch (Exception ex)
            {
                ViewBag.Eroare = $"Eroare la conectarea cu Ollama: {ex.Message}";
            }

            return View();
        }
    }
}