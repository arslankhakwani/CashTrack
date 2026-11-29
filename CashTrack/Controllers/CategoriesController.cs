using System.Security.Claims;
using CashTrack.Data;
using CashTrack.Models;
using CashTrack.Services;
using CashTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Controllers;

/// <summary>
/// Manages CRUD operations for the logged-in user's expense categories.
/// All queries are strictly scoped by the authenticated user's Id.
/// </summary>
[Authorize]
public class CategoriesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IBudgetService _budgetService;

    // Default starter categories offered to new users with editable PKR limits
    private static readonly (string Name, string Color, string Icon, decimal MonthlyLimit)[] DefaultCategories =
    [
        ("Food", "#198754", "bi-basket", 25000.00m),
        ("Transport", "#0d6efd", "bi-car-front", 10000.00m),
        ("Bills", "#dc3545", "bi-receipt", 30000.00m),
        ("Shopping", "#6f42c1", "bi-bag", 15000.00m),
        ("Health", "#20c997", "bi-heart-pulse", 8000.00m),
        ("Other", "#6c757d", "bi-tag", 10000.00m)
    ];

    public CategoriesController(ApplicationDbContext context, IBudgetService budgetService)
    {
        _context = context;
        _budgetService = budgetService;
    }

    // GET: /Categories
    public async Task<IActionResult> Index()
    {
        var userId = GetUserId();

        var budgetStatuses = await _budgetService.GetAllActiveCategoryMonthlyStatusesAsync(userId);

        var activeCategories = budgetStatuses
            .Select(s => new CategoryListItemViewModel
            {
                Id = s.CategoryId,
                Name = s.CategoryName,
                Color = s.Color,
                Icon = s.Icon,
                MonthlyLimit = s.MonthlyLimit,
                SpentThisMonth = s.SpentAmount,
                RemainingThisMonth = s.RemainingAmount,
                PercentUsed = s.PercentUsed,
                ProgressBarPercent = s.ProgressBarPercent,
                AlertLevel = s.AlertLevel
            })
            .ToList();

        var hasAnyCategories = activeCategories.Count > 0 ||
            await _context.Categories.AnyAsync(c => c.UserId == userId);

        var viewModel = new CategoryIndexViewModel
        {
            Categories = activeCategories,
            HasAnyCategories = hasAnyCategories
        };

        return View(viewModel);
    }

    // GET: /Categories/Create
    public IActionResult Create()
    {
        return View(new CategoryFormViewModel());
    }

    // POST: /Categories/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryFormViewModel model)
    {
        var userId = GetUserId();
        model.Name = model.Name?.Trim() ?? string.Empty;
        model.Color = model.Color?.Trim() ?? "#0d6efd";
        model.Icon = string.IsNullOrWhiteSpace(model.Icon) ? null : model.Icon.Trim();

        // Server-side duplicate name check for this user's active categories
        if (!string.IsNullOrEmpty(model.Name) && await IsDuplicateNameAsync(userId, model.Name))
        {
            ModelState.AddModelError(nameof(model.Name), "You already have a category with this name.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var category = new Category
        {
            Name = model.Name,
            Color = model.Color,
            Icon = model.Icon,
            MonthlyLimit = Math.Round(model.MonthlyLimit!.Value, 2, MidpointRounding.AwayFromZero),
            IsActive = true,
            UserId = userId
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category \"{category.Name}\" was created.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Categories/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var userId = GetUserId();

        var category = await _context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId && c.IsActive);

        if (category is null)
        {
            return NotFound();
        }

        var model = new CategoryFormViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Color = category.Color,
            Icon = category.Icon,
            MonthlyLimit = category.MonthlyLimit
        };

        return View(model);
    }

    // POST: /Categories/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoryFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var userId = GetUserId();
        model.Name = model.Name?.Trim() ?? string.Empty;
        model.Color = model.Color?.Trim() ?? "#0d6efd";
        model.Icon = string.IsNullOrWhiteSpace(model.Icon) ? null : model.Icon.Trim();

        var category = await _context.Categories
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId && c.IsActive);

        if (category is null)
        {
            return NotFound();
        }

        // Server-side duplicate name check excluding the current category
        if (!string.IsNullOrEmpty(model.Name) && await IsDuplicateNameAsync(userId, model.Name, excludeId: id))
        {
            ModelState.AddModelError(nameof(model.Name), "You already have a category with this name.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        category.Name = model.Name;
        category.Color = model.Color;
        category.Icon = model.Icon;
        category.MonthlyLimit = Math.Round(model.MonthlyLimit!.Value, 2, MidpointRounding.AwayFromZero);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category \"{category.Name}\" was updated.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Categories/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var userId = GetUserId();

        var category = await _context.Categories
            .AsNoTracking()
            .Where(c => c.Id == id && c.UserId == userId && c.IsActive)
            .Select(c => new CategoryListItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                Color = c.Color,
                Icon = c.Icon,
                MonthlyLimit = c.MonthlyLimit
            })
            .FirstOrDefaultAsync();

        if (category is null)
        {
            return NotFound();
        }

        return View(category);
    }

    // POST: /Categories/Delete/5
    // Soft-deletes the category by setting IsActive = false instead of deleting the row.
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var userId = GetUserId();

        var category = await _context.Categories
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId && c.IsActive);

        if (category is null)
        {
            return NotFound();
        }

        category.IsActive = false;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Category \"{category.Name}\" was deactivated. Past expenses remain intact.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Categories/SeedDefaults
    // Adds starter categories for a user, skipping any that already exist as active categories.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SeedDefaults()
    {
        var userId = GetUserId();

        var existingNames = await _context.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.IsActive)
            .Select(c => c.Name.ToLower())
            .ToListAsync();

        var existingSet = new HashSet<string>(existingNames);
        var addedCount = 0;

        foreach (var item in DefaultCategories)
        {
            if (existingSet.Contains(item.Name.ToLower()))
            {
                continue;
            }

            _context.Categories.Add(new Category
            {
                Name = item.Name,
                Color = item.Color,
                Icon = item.Icon,
                MonthlyLimit = item.MonthlyLimit,
                IsActive = true,
                UserId = userId
            });
            addedCount++;
        }

        if (addedCount > 0)
        {
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Added {addedCount} default categories. You can edit any monthly limit anytime.";
        }
        else
        {
            TempData["SuccessMessage"] = "All default categories are already in your list.";
        }

        return RedirectToAction(nameof(Index));
    }

    // GET: /Categories/IsNameAvailable?name=Food&id=0
    // Client-side remote validation endpoint scoped strictly to the logged-in user.
    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> IsNameAvailable(string name, int id = 0)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            return Json(true);
        }

        var userId = GetUserId();
        var isDuplicate = await IsDuplicateNameAsync(userId, trimmed, excludeId: id > 0 ? id : null);
        return Json(!isDuplicate);
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Authenticated user ID claim is missing.");
    }

    private Task<bool> IsDuplicateNameAsync(string userId, string name, int? excludeId = null)
    {
        var normalized = name.Trim().ToLower();
        return _context.Categories.AnyAsync(c =>
            c.UserId == userId &&
            c.IsActive &&
            c.Name.ToLower() == normalized &&
            (!excludeId.HasValue || c.Id != excludeId.Value));
    }
}

