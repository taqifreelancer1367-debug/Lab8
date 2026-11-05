using Lab8.Data;
using Lab8.Model;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Lab8.Pages.Products
{
    public class EditModel : PageModel
    {
        private readonly ProductRepository _repository;
        private readonly ProductImageService _images;

        public EditModel(
            ProductRepository repository,
            ProductImageService images)
        {
            _repository = repository;
            _images = images;
        }

        [BindProperty]
        public Product Product { get; set; } = new();

        [BindProperty]
        public IFormFile? ImageFile { get; set; }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var product = await _repository.GetByIdAsync(id);

            if (product == null)
                return NotFound();

            Product = product;

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(int id)
        {
            if (id != Product.Id)
                return BadRequest();

            var existing = await _repository.GetByIdAsync(id);

            if (existing == null)
                return NotFound();

            // Validate the uploaded file, if any
            if (ImageFile != null && ImageFile.Length > 0)
            {
                string? error = _images.Validate(ImageFile);

                if (error != null)
                    ModelState.AddModelError(nameof(ImageFile), error);
            }

            // If validation fails, restore the existing image URL before redisplaying the page
            if (!ModelState.IsValid)
            {
                Product.ImageUrl = existing.ImageUrl;
                return Page();
            }

            string oldImageUrl = existing.ImageUrl;
            string newImageUrl = oldImageUrl;

            // Save the new image to the file system
            if (ImageFile != null && ImageFile.Length > 0)
                newImageUrl = await _images.SaveAsync(ImageFile);

            Product.ImageUrl = newImageUrl;

            try
            {
                // Attempt to save changes to the database
                bool updated = await _repository.UpdateAsync(Product);

                if (!updated)
                {
                    // Rollback: delete the newly uploaded image if DB update returns false
                    if (newImageUrl != oldImageUrl)
                        _images.Delete(newImageUrl);

                    return NotFound();
                }
            }
            catch
            {
                // Rollback: delete the newly uploaded image if DB update throws an exception
                if (newImageUrl != oldImageUrl)
                    _images.Delete(newImageUrl);

                throw;
            }

            // Cleanup: delete the old image if a new one was successfully saved and linked
            if (newImageUrl != oldImageUrl)
                _images.Delete(oldImageUrl);

            TempData["Success"] = "Product updated successfully.";

            return RedirectToPage("Index");
        }
    }
}