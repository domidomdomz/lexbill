using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using LexBill.Api.Common.Storage;
using LexBill.Api.Features.Attachments;
using LexBill.Api.Features.Auth;
using LexBill.Api.Features.Contacts;
using LexBill.Api.Features.Expenses;
using LexBill.Api.Features.Matters;
using LexBill.Api.Persistence;
using LexBill.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexBill.IntegrationTests.Features;

[Collection(PostgresCollection.Name)]
public sealed class ExpensesTests(PostgresFixture postgres) : IAsyncLifetime
{
    private LexBillWebAppFactory _factory = null!;

    private static readonly byte[] ValidJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] ValidWebp = [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50];
    private static readonly byte[] ValidPdf = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<<>>\nendobj\n");

    public async Task InitializeAsync()
    {
        _factory = new LexBillWebAppFactory(postgres.ConnectionString);
        await _factory.EnsureMigratedAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Fact]
    public async Task Upload_attachment_accepts_valid_magic_bytes_and_rejects_spoofed_or_oversized_files()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Storage Alpha LLP");

        // Valid JPEG, PNG, WebP, PDF
        foreach (var (name, bytes, expectedType) in new[]
        {
            ("receipt.jpg", ValidJpeg, "image/jpeg"),
            ("receipt.png", ValidPng, "image/png"),
            ("receipt.webp", ValidWebp, "image/webp"),
            ("receipt.pdf", ValidPdf, "application/pdf"),
        })
        {
            using var content = CreateFileContent(name, bytes, "application/octet-stream");
            var uploadRes = await client.PostAsync("/api/attachments", content);
            Assert.Equal(HttpStatusCode.Created, uploadRes.StatusCode);

            var dto = await uploadRes.Content.ReadFromJsonAsync<AttachmentDto>();
            Assert.NotNull(dto);
            Assert.Equal(expectedType, dto.ContentType);
            Assert.Equal(bytes.Length, dto.SizeBytes);

            var downloadRes = await client.GetAsync($"/api/attachments/{dto.Id}/download");
            Assert.Equal(HttpStatusCode.OK, downloadRes.StatusCode);
            Assert.Equal(expectedType, downloadRes.Content.Headers.ContentType?.MediaType);
            var downloaded = await downloadRes.Content.ReadAsByteArrayAsync();
            Assert.Equal(bytes, downloaded);
        }

        // Spoofed file claiming to be JPEG
        var spoofedBytes = Encoding.UTF8.GetBytes("<script>alert('xss')</script>");
        using (var spoofedContent = CreateFileContent("fake.jpg", spoofedBytes, "image/jpeg"))
        {
            var spoofedRes = await client.PostAsync("/api/attachments", spoofedContent);
            Assert.Equal(HttpStatusCode.BadRequest, spoofedRes.StatusCode);
        }

        // Oversized (> 5 MB) JPEG
        var oversized = new byte[FileSignatureValidator.MaxFileSizeBytes + 1];
        ValidJpeg.CopyTo(oversized, 0);
        using (var oversizedContent = CreateFileContent("huge.jpg", oversized, "image/jpeg"))
        {
            var oversizedRes = await client.PostAsync("/api/attachments", oversizedContent);
            Assert.Equal(HttpStatusCode.BadRequest, oversizedRes.StatusCode);
        }
    }

    [Fact]
    public async Task Expense_crud_and_direct_receipt_upload_work_end_to_end()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Expense Alpha LLP");
        var matter = await CreateMatterAsync(client, "Commercial Litigation");

        var createRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 20),
            Category: "Filing Fee",
            Description: "Court e-filing fee",
            Amount: 425.50m,
            IsBillable: true));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(created);
        Assert.Equal(425.50m, created.Amount);
        Assert.Null(created.ReceiptAttachmentId);

        // Upload receipt directly to expense
        using (var receiptContent = CreateFileContent("filing-receipt.pdf", ValidPdf, "application/pdf"))
        {
            var receiptRes = await client.PostAsync($"/api/expenses/{created.Id}/receipt", receiptContent);
            Assert.Equal(HttpStatusCode.OK, receiptRes.StatusCode);

            var withReceipt = await receiptRes.Content.ReadFromJsonAsync<ExpenseDto>();
            Assert.NotNull(withReceipt);
            Assert.NotNull(withReceipt.ReceiptAttachmentId);
            Assert.Equal("application/pdf", withReceipt.ReceiptContentType);
            Assert.Equal("filing-receipt.pdf", withReceipt.ReceiptFileName);
        }

        // List filtered by matterId & unbilledOnly
        var list = await client.GetFromJsonAsync<List<ExpenseDto>>(
            $"/api/expenses?matterId={matter.Id}&unbilledOnly=true");
        Assert.NotNull(list);
        Assert.Single(list);
        Assert.Equal(created.Id, list[0].Id);

        // Update expense
        var updateRes = await client.PutAsJsonAsync($"/api/expenses/{created.Id}", new UpdateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 20),
            Category: "Filing Fee",
            Description: "Updated court e-filing fee",
            Amount: 450.00m,
            IsBillable: true,
            ReceiptAttachmentId: list[0].ReceiptAttachmentId));
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updated = await updateRes.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(updated);
        Assert.Equal(450.00m, updated.Amount);

        // Delete expense
        var deleteRes = await client.DeleteAsync($"/api/expenses/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteRes.StatusCode);

        var getAfterDelete = await client.GetAsync($"/api/expenses/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }

    [Fact]
    public async Task Billed_expense_cannot_be_edited_deleted_or_have_receipt_replaced()
    {
        using var client = _factory.CreateBrowserClient();
        await RegisterFirmAsync(client, "Expense Billed LLP");
        var matter = await CreateMatterAsync(client, "M&A Closing");

        var createRes = await client.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 20),
            Category: "Courier",
            Description: "Overnight closing binder",
            Amount: 85.00m,
            IsBillable: true));
        var created = (await createRes.Content.ReadFromJsonAsync<ExpenseDto>())!;

        // Simulate billing by setting InvoiceLineId directly in DB
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE expenses SET \"InvoiceLineId\" = {Guid.NewGuid()} WHERE \"Id\" = {created.Id}");
        }

        var putRes = await client.PutAsJsonAsync($"/api/expenses/{created.Id}", new UpdateExpenseRequest(
            MatterId: matter.Id,
            ExpenseDate: new DateOnly(2026, 12, 20),
            Category: "Courier",
            Description: "Attempted edit",
            Amount: 90.00m,
            IsBillable: true));
        Assert.Equal(HttpStatusCode.Conflict, putRes.StatusCode);

        var delRes = await client.DeleteAsync($"/api/expenses/{created.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delRes.StatusCode);

        using var receiptContent = CreateFileContent("late.jpg", ValidJpeg, "image/jpeg");
        var receiptRes = await client.PostAsync($"/api/expenses/{created.Id}/receipt", receiptContent);
        Assert.Equal(HttpStatusCode.Conflict, receiptRes.StatusCode);
    }

    [Fact]
    public async Task Cross_tenant_attachment_download_and_expense_access_return_404()
    {
        using var firmAClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmAClient, "Expense Tenant A LLP");
        var matterA = await CreateMatterAsync(firmAClient, "Tenant A Matter");

        var createRes = await firmAClient.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            MatterId: matterA.Id,
            ExpenseDate: new DateOnly(2026, 12, 20),
            Category: "Travel",
            Description: "Confidential deposition flight",
            Amount: 620.00m,
            IsBillable: true));
        var expenseA = (await createRes.Content.ReadFromJsonAsync<ExpenseDto>())!;

        using var receiptContent = CreateFileContent("flight.jpg", ValidJpeg, "image/jpeg");
        var receiptRes = await firmAClient.PostAsync($"/api/expenses/{expenseA.Id}/receipt", receiptContent);
        var expenseWithReceipt = (await receiptRes.Content.ReadFromJsonAsync<ExpenseDto>())!;
        var attachmentId = expenseWithReceipt.ReceiptAttachmentId!.Value;

        // Firm B should get 404 for both attachment and expense
        using var firmBClient = _factory.CreateBrowserClient();
        await RegisterFirmAsync(firmBClient, "Expense Tenant B LLP");

        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/attachments/{attachmentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/attachments/{attachmentId}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/attachments/{attachmentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.GetAsync($"/api/expenses/{expenseA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await firmBClient.DeleteAsync($"/api/expenses/{expenseA.Id}")).StatusCode);
    }

    private static MultipartFormDataContent CreateFileContent(string fileName, byte[] bytes, string contentType)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private static async Task RegisterFirmAsync(HttpClient client, string firmName)
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var res = await client.PostAsJsonAsync("/api/auth/register-firm", new RegisterFirmRequest(
            FirmName: firmName,
            FullName: "Admin User",
            Email: $"admin-{unique}@example.com",
            Password: "Password123"));
        res.EnsureSuccessStatusCode();
    }

    private static async Task<MatterDetailDto> CreateMatterAsync(HttpClient client, string title)
    {
        var contactRes = await client.PostAsJsonAsync("/api/contacts", new UpsertContactRequest(
            "Organization", null, null, $"Client for {title}", $"client-{Guid.NewGuid():N}@expense.test", null, null, null));
        contactRes.EnsureSuccessStatusCode();
        var contact = (await contactRes.Content.ReadFromJsonAsync<ContactDto>())!;

        var matterRes = await client.PostAsJsonAsync("/api/matters", new UpsertMatterRequest(
            title, null, contact.Id, null, null, "Open", "Hourly", null, null, new DateOnly(2026, 1, 1), null));
        matterRes.EnsureSuccessStatusCode();
        return (await matterRes.Content.ReadFromJsonAsync<MatterDetailDto>())!;
    }
}
