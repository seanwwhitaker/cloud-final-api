using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "ApiWhitaker", Version = "v1" });

    var apiKeyScheme = new OpenApiSecurityScheme
    {
        Name = "X-API-Key",
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "API Key Authentication"
    };

    c.AddSecurityDefinition("ApiKey", apiKeyScheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { apiKeyScheme, Array.Empty<string>() }
    });
});

// In-memory store
builder.Services.AddSingleton<InMemoryBookStore>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

// API key middleware
//app.UseMiddleware<ApiKeyMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.Run();


// ===== Models =====

public class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public int Year { get; set; }
}

// ===== In-memory data store =====

public class InMemoryBookStore
{
    private readonly List<Book> _books = new();
    private int _nextId = 1;

    public List<Book> GetAll() => _books;

    public Book? Get(int id) => _books.FirstOrDefault(b => b.Id == id);

    public Book Add(Book book)
    {
        book.Id = _nextId++;
        _books.Add(book);
        return book;
    }

    public bool Update(int id, Book updated)
    {
        var existing = Get(id);
        if (existing == null) return false;

        existing.Title = updated.Title;
        existing.Author = updated.Author;
        existing.Year = updated.Year;

        return true;
    }

    public bool Delete(int id)
    {
        var existing = Get(id);
        if (existing == null) return false;

        _books.Remove(existing);
        return true;
    }
}

// ===== API key middleware =====

public class ApiKeyMiddleware
{
    private readonly RequestDelegate _next;
    private const string HeaderName = "X-API-Key";
    private const string ApiKeyValue = "supersecretkey123";

    public ApiKeyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Allow Swagger without API key
        if (context.Request.Path.StartsWithSegments("/swagger"))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(HeaderName, out var key))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("API Key not provided.");
            return;
        }

        if (key != ApiKeyValue)
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Invalid API Key.");
            return;
        }

        await _next(context);
    }
}

// ===== Controller =====

[ApiController]
[Route("api/[controller]")]
public class BooksController : ControllerBase
{
    private readonly InMemoryBookStore _store;

    public BooksController(InMemoryBookStore store)
    {
        _store = store;
    }

    [HttpGet]
    public ActionResult<IEnumerable<Book>> GetAll()
    {
        return Ok(_store.GetAll());
    }

    [HttpGet("{id}")]
    public ActionResult<Book> Get(int id)
    {
        var book = _store.Get(id);
        if (book == null) return NotFound();
        return Ok(book);
    }

    [HttpPost]
    public ActionResult<Book> Create(Book book)
    {
        var created = _store.Add(book);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    public IActionResult Update(int id, Book book)
    {
        var updated = _store.Update(id, book);
        if (!updated) return NotFound();
        return NoContent();
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(int id)
    {
        var deleted = _store.Delete(id);
        if (!deleted) return NotFound();
        return NoContent();
    }
}
