using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace Jolisoft.Demo.WebAPI.Controllers;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(IObjectStorage storage) : ControllerBase
{
    private const string Bucket = "documents";

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StoredObject>>> List(CancellationToken cancellationToken)
        => Ok(await storage.ListAsync(Bucket, cancellationToken));

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FileSystemObjectStorage.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileSystemObjectStorage.MaxBytes + 65536)]
    public async Task<ActionResult<StoredObject>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length > FileSystemObjectStorage.MaxBytes) return StatusCode(413, "Files may contain at most 10 MiB.");
        try
        {
            await using var stream = file.OpenReadStream();
            var metadata = await storage.PutAsync(Bucket, Guid.NewGuid(), file.FileName,
                string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType, stream, cancellationToken);
            return CreatedAtAction(nameof(Download), new { key = metadata.Key }, metadata);
        }
        catch (ArgumentException error) { return BadRequest(error.Message); }
        catch (ObjectTooLargeException error) { return StatusCode(413, error.Message); }
    }

    [HttpGet("{key:guid}")]
    public async Task<IActionResult> Download(Guid key, CancellationToken cancellationToken)
    {
        var item = await storage.GetAsync(Bucket, key, cancellationToken);
        return item == null ? NotFound() : File(item.Content, "application/octet-stream", item.Metadata.FileName);
    }

    [HttpDelete("{key:guid}")]
    public async Task<IActionResult> Delete(Guid key, CancellationToken cancellationToken)
        => await storage.DeleteAsync(Bucket, key, cancellationToken) ? NoContent() : NotFound();
}
