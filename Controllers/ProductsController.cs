using Eleganzeblend_byNozzy.Data;
using Eleganzeblend_byNozzy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Eleganzeblend_byNozzy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class ProductsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public ProductsController(ApplicationDbContext context, IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        public static class SizeHelper
        {
            public static Dictionary<string, string> GetAdultSizeChart()
            {
                return new Dictionary<string, string>
                {
                    {"XS", "Chest: 32-34\", Waist: 26-28\""},
                    {"S", "Chest: 35-37\", Waist: 29-31\""},
                    {"M", "Chest: 38-40\", Waist: 32-34\""},
                    {"L", "Chest: 41-43\", Waist: 35-37\""},
                    {"XL", "Chest: 44-46\", Waist: 38-40\""},
                    {"XXL", "Chest: 47-49\", Waist: 41-43\""},
                    {"XXXL", "Chest: 50-52\", Waist: 44-46\""}
                };
            }

            public static Dictionary<string, string> GetKidsSizeChart()
            {
                return new Dictionary<string, string>
                {
                    {"0-6 months", "Height: 24-27\", Weight: 12-17 lbs"},
                    {"6-12 months", "Height: 27-30\", Weight: 17-22 lbs"},
                    {"1-2 years", "Height: 30-34\", Weight: 22-28 lbs"},
                    {"2-4 years", "Height: 34-40\", Weight: 28-36 lbs"},
                    {"4-6 years", "Height: 40-45\", Weight: 36-46 lbs"},
                    {"6-8 years", "Height: 45-50\", Weight: 46-56 lbs"},
                    {"8-10 years", "Height: 50-55\", Weight: 56-68 lbs"},
                    {"10-12 years", "Height: 55-60\", Weight: 68-82 lbs"},
                    {"12+ years", "Height: 60+\", Weight: 82+ lbs"}
                };
            }
        }

        // GET: Products
        public async Task<IActionResult> Index(string categoryFilter = "", string sizeFilter = "", string searchString = "")
        {
            IQueryable<Product> products = _context.Products
                .Include(p => p.Category);

            // Apply filters if specified
            if (!string.IsNullOrEmpty(categoryFilter))
            {
                products = products.Where(p => p.Category.Name == categoryFilter);
            }

            if (!string.IsNullOrEmpty(searchString))
            {
                products = products.Where(p => p.Name.Contains(searchString) ||
                                           p.Description.Contains(searchString));
            }

            // Populate filter dropdowns
            ViewBag.CategoryFilters = new SelectList(_context.Categories, "Name", "Name", categoryFilter);
            ViewBag.CurrentCategoryFilter = categoryFilter;
            ViewBag.CurrentSearchString = searchString;

            return View(await products.OrderBy(p => p.Name).ToListAsync());
        }

        // GET: Products/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return BadRequest();
            }
            Product product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
            {
                return NotFound();
            }
            return View(product);
        }

        // GET: Products/Create
        public IActionResult Create()
        {
            // Initialize new product with default values
            var product = new Product
            {
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                Featured = false
            };

            // Only populate Category dropdown (remove others)
            ViewBag.CategoryId = new SelectList(_context.Categories, "Id", "Name");

            return View(product);
        }

        // POST: Products/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Product product, IFormFile ImageFile)
        {
            // Debug: Log the received data
            System.Diagnostics.Debug.WriteLine($"Product Name: {product.Name}");
            System.Diagnostics.Debug.WriteLine($"CategoryId: {product.CategoryId}");
            System.Diagnostics.Debug.WriteLine($"Price: {product.Price}");

            // Debug: Log ModelState errors
            if (!ModelState.IsValid)
            {
                foreach (var modelError in ModelState)
                {
                    foreach (var error in modelError.Value.Errors)
                    {
                        System.Diagnostics.Debug.WriteLine($"Validation Error - {modelError.Key}: {error.ErrorMessage}");
                    }
                }
            }

            if (ModelState.IsValid)
            {
                // Handle image upload
                if (ImageFile != null && ImageFile.Length > 0)
                {
                    string uploadsFolder = Path.Combine(_environment.WebRootPath, "Uploads");
                    if (!Directory.Exists(uploadsFolder))
                    {
                        Directory.CreateDirectory(uploadsFolder);
                    }

                    string fileName = Path.GetFileNameWithoutExtension(ImageFile.FileName);
                    string extension = Path.GetExtension(ImageFile.FileName);
                    fileName = $"{fileName}_{DateTime.Now:yyyyMMddHHmmss}{extension}";
                    string filePath = Path.Combine(uploadsFolder, fileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await ImageFile.CopyToAsync(fileStream);
                    }

                    product.ImageUrl = "/Uploads/" + fileName;
                }

                // Set additional properties
                product.CreatedAt = DateTime.Now;
                product.UpdatedAt = DateTime.Now;

                _context.Products.Add(product);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            // If we got this far, something failed; redisplay form
            ViewBag.CategoryId = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);
            return View(product);
        }

        // GET: Products/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return BadRequest();
            }
            Product product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            // Populate ViewBag with dropdown options
            ViewBag.CategoryId = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);

            return View(product);
        }

        // POST: Products/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Product product, IFormFile ImageFile)
        {
            if (ModelState.IsValid)
            {
                // Handle image update
                if (ImageFile != null && ImageFile.Length > 0)
                {
                    // Delete old image if exists
                    if (!string.IsNullOrEmpty(product.ImageUrl))
                    {
                        string oldPath = Path.Combine(_environment.WebRootPath, product.ImageUrl.TrimStart('/'));
                        if (System.IO.File.Exists(oldPath))
                        {
                            System.IO.File.Delete(oldPath);
                        }
                    }

                    // Save new image
                    string uploadsFolder = Path.Combine(_environment.WebRootPath, "Uploads");
                    if (!Directory.Exists(uploadsFolder))
                    {
                        Directory.CreateDirectory(uploadsFolder);
                    }

                    string fileName = Path.GetFileNameWithoutExtension(ImageFile.FileName);
                    string extension = Path.GetExtension(ImageFile.FileName);
                    fileName = $"{fileName}_{DateTime.Now:yyyyMMddHHmmss}{extension}";
                    string filePath = Path.Combine(uploadsFolder, fileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await ImageFile.CopyToAsync(fileStream);
                    }

                    product.ImageUrl = "/Uploads/" + fileName;
                }

                // Update tracking
                product.UpdatedAt = DateTime.Now;

                _context.Entry(product).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            // If we got this far, something failed; redisplay form
            ViewBag.CategoryId = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);
            return View(product);
        }

        // GET: Products/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return BadRequest();
            }
            Product product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }
            return View(product);
        }

        // POST: Products/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            Product product = await _context.Products.FindAsync(id);

            // Delete associated image
            if (!string.IsNullOrEmpty(product.ImageUrl))
            {
                string path = Path.Combine(_environment.WebRootPath, product.ImageUrl.TrimStart('/'));
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // Toggle featured status
        [HttpPost]
        public async Task<JsonResult> ToggleFeatured(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product != null)
            {
                product.Featured = !product.Featured;
                product.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                return Json(new { success = true, featured = product.Featured });
            }
            return Json(new { success = false });
        }

        // Get featured products
        public async Task<IActionResult> Featured()
        {
            var featuredProducts = await _context.Products
                .Include(p => p.Category)
                .Where(p => p.Featured && p.Stock > 0)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return View(featuredProducts);
        }
    }
}