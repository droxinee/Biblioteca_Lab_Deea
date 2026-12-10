using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using System.Diagnostics;
using Microsoft.Extensions.ML;

public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;
    private readonly DocumentIndex _index;

    public BooksController(
        LibraryContext context,
        ILogger<BooksController> logger,
        DocumentIndex index)
    {
        _context = context;
        _logger = logger;
        _index = index;
    }

    // GET: BOOKS
    // GET: BOOKS
    public async Task<IActionResult> Index(
        string? sortOrder, string? currentFilter,
        string? searchString, int? pageNumber,
        int? yearFrom, int? yearTo)
    {
        ViewData["CurrentSort"] = sortOrder;
        ViewData["TitleSortParm"] = sortOrder == "title" ? "title_desc" : "title";
        ViewData["PriceSortParm"] = sortOrder == "price" ? "price_desc" : "price";
        ViewData["AuthorSortParm"] = sortOrder == "author" ? "author_desc" : "author";

        ViewData["YearFrom"] = yearFrom;
        ViewData["YearTo"] = yearTo;

        if (searchString != null)
            pageNumber = 1;
        else
            searchString = currentFilter;

        ViewData["CurrentFilter"] = searchString;

        var books = _context.Book.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(searchString))
            books = books.Where(b => b.Title.Contains(searchString));

        if (yearFrom.HasValue)
            books = books.Where(b => b.Year >= yearFrom.Value);

        if (yearTo.HasValue)
            books = books.Where(b => b.Year <= yearTo.Value);

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title).ThenBy(b => b.ID),
            "title_desc" => books.OrderByDescending(b => b.Title).ThenBy(b => b.ID),
            "price" => books.OrderBy(b => b.Price).ThenBy(b => b.ID),
            "price_desc" => books.OrderByDescending(b => b.Price).ThenBy(b => b.ID),
            "author" => books.OrderBy(b => b.Author!.LastName).ThenBy(b => b.ID),
            "author_desc" => books.OrderByDescending(b => b.Author!.LastName).ThenBy(b => b.ID),
            _ => books.OrderByDescending(b => b.Orders.Count).ThenBy(b => b.ID)
        };

        var rows = books.Select(b => new BookListItem(
            b.ID,
            b.Title,
            b.Author != null ? b.Author.FirstName + " " + b.Author.LastName : "",
            b.Genre != null ? b.Genre.Name : "",
            b.Price,
            b.Orders.Count));

        const int pageSize = 7;

        return View(await PaginatedList<BookListItem>
            .CreateAsync(rows, pageNumber ?? 1, pageSize));
    }

    // GET: BOOKS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
            return NotFound();

        var book = await _context.Book
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders)
            .ThenInclude(o => o.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ID == id);

        if (book == null)
            return NotFound();

        return View(book);
    }

    // GET: BOOKS/Create
    public IActionResult Create()
    {
        LoadDropdowns();
        return View();
    }

    // POST: BOOKS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,Title,Year,Price,Description,AuthorID,GenreID")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            await _index.IndexBookAsync(_context, book.ID);
            return RedirectToAction(nameof(Index));
        }
        LoadDropdowns(book.AuthorID, book.GenreID);
        return View(book);
    }

    // GET: BOOKS/Edit/5
    // GET: BOOKS/Edit/5
    // GET: Books/Edit/5
    // GET: Books/Edit/5

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
            return NotFound();

        var book = await _context.Book.FindAsync(id);

        if (book == null)
            return NotFound();

        var vm = new BookEditViewModel
        {
            ID = book.ID,
            Title = book.Title,
            Price = book.Price,
            AuthorID = book.AuthorID,
            GenreID = book.GenreID
        };

        LoadDropdowns(vm.AuthorID, vm.GenreID);
        return View(vm);
    }

    // POST: Books/Edit/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID)
            return NotFound();

        if (!ModelState.IsValid)
        {
            LoadDropdowns(vm.AuthorID, vm.GenreID);
            return View(vm);
        }

        var book = await _context.Book.FindAsync(id);

        if (book == null)
            return NotFound();

        book.Title = vm.Title;
        book.Price = vm.Price;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
        await _index.IndexBookAsync(_context, book.ID);

        return RedirectToAction(nameof(Index));
    }

    // GET: BOOKS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // POST: BOOKS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var book = await _context.Book.FindAsync(id);
        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        await _index.RemoveBookAsync(id);
        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }

    private void LoadDropdowns(int? authorId = null, int? genreId = null)
    {
        ViewData["AuthorID"] = new SelectList(
            _context.Author.OrderBy(a => a.LastName),
            "ID", "FullName", authorId);

        ViewData["GenreID"] = new SelectList(
            _context.Genre.OrderBy(g => g.Name),
            "ID", "Name", genreId);
    }
    public record SuggestGenreRequest(string Description);

    [HttpPost]
    public IActionResult SuggestGenre(
        [FromBody] SuggestGenreRequest req,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(req.Description))
            return BadRequest("Descrierea este goală.");

        var p = pool.Predict("GenreClassifier",
            new BookText { Description = req.Description });

        return Json(new
        {
            genre = p.Genre,
            confidence = p.Score.Max()
        });
    }
}
