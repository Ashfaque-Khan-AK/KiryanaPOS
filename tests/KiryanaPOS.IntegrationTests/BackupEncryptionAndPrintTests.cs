using System.Text;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Catalog;
using KiryanaPOS.Contracts.Parties;
using KiryanaPOS.Contracts.Printing;
using KiryanaPOS.Contracts.Sales;
using KiryanaPOS.IntegrationTests.Infrastructure;

namespace KiryanaPOS.IntegrationTests;

public sealed class BackupEncryptionAndPrintTests
{
    [Fact]
    public async Task Encrypted_scheduled_backup_enforces_interval_retention_and_restores_with_key()
    {
        await using var host = await PosTestHost.CreateAsync();
        var settings = new Dictionary<string, string?>
        {
            ["Backup:EncryptionKey"] = "integration-test-backup-passphrase",
            ["Backup:ScheduleEnabled"] = "true",
            ["Backup:ScheduleIntervalMinutes"] = "1",
            ["Backup:RetentionDays"] = "0",
            ["Backup:RetentionCount"] = "1"
        };

        var policy = await host.BackupAsync(settings, service => service.GetBackupPolicyAsync());
        Assert.True(policy.ScheduleEnabled);
        Assert.True(policy.EncryptionEnabled);
        Assert.Equal(1, policy.ScheduleIntervalMinutes);
        Assert.Equal(0, policy.RetentionDays);
        Assert.Equal(1, policy.RetentionCount);

        var scheduled = await host.BackupAsync(settings, service => service.CreateScheduledBackupIfDueAsync());
        Assert.NotNull(scheduled);
        Assert.Equal("Scheduled", scheduled!.BackupType);
        Assert.Equal("Verified", scheduled.Status);
        Assert.True(scheduled.IsEncrypted);
        Assert.EndsWith(".enc", scheduled.FileName, StringComparison.Ordinal);
        var scheduledPath = Path.Combine(Path.GetDirectoryName(host.DatabasePath)!, scheduled.RelativePath);
        Assert.True(File.Exists(scheduledPath));
        var header = new byte[16];
        await using (var stream = File.OpenRead(scheduledPath))
        {
            await stream.ReadExactlyAsync(header);
        }

        Assert.False(header.AsSpan(0, 16).SequenceEqual("SQLite format 3\0"u8));

        var notDue = await host.BackupAsync(settings, service => service.CreateScheduledBackupIfDueAsync());
        Assert.Null(notDue);

        var manual = await host.BackupAsync(settings, service => service.CreateBackupAsync());
        Assert.True(manual.IsEncrypted);
        var manualPath = Path.Combine(Path.GetDirectoryName(host.DatabasePath)!, manual.RelativePath);
        Assert.True(File.Exists(manualPath));
        Assert.False(File.Exists(scheduledPath), "RetentionCount=1 should prune the older scheduled backup.");
        var afterRetention = await host.BackupAsync(settings, service => service.GetBackupsAsync());
        Assert.DoesNotContain(afterRetention, item => item.Id == scheduled.Id);
        Assert.Contains(afterRetention, item => item.Id == manual.Id);

        var laterCustomer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Created After Encrypted Backup", null, null, 0, true)));

        var missingKey = await Assert.ThrowsAsync<AppException>(() => host.BackupAsync(
            new Dictionary<string, string?>(),
            service => service.RestoreBackupAsync(manual.Id)));
        Assert.Equal("backup_encryption_key_missing", missingKey.Code);

        var restore = await host.BackupAsync(settings, service => service.RestoreBackupAsync(manual.Id));
        Assert.True(restore.Restored);
        Assert.Equal("PreRestore", restore.PreRestoreBackup.BackupType);
        Assert.True(restore.PreRestoreBackup.IsEncrypted);
        Assert.Equal("Verified", restore.PreRestoreBackup.Status);

        var customersAfter = await host.PartyAsync(service => service.GetCustomersAsync());
        Assert.DoesNotContain(customersAfter, item => item.Id == laterCustomer.Id);
        var backups = await host.BackupAsync(settings, service => service.GetBackupsAsync());
        Assert.Contains(backups, item => item.Id == manual.Id && item.Status == "Verified");
        Assert.Contains(backups, item => item.Id == restore.PreRestoreBackup.Id);

        var backupDirectory = Path.GetDirectoryName(manualPath)!;
        Assert.Empty(Directory.GetFiles(backupDirectory, ".restore-*.db"));
        Assert.Empty(Directory.GetFiles(backupDirectory, "*.backup.tmp"));
        Assert.Empty(Directory.GetFiles(backupDirectory, "*.partial"));
    }

    [Fact]
    public async Task Receipt_templates_render_durable_print_jobs_and_enforce_status_transitions()
    {
        await using var host = await PosTestHost.CreateAsync();
        var bootstrap = await host.CatalogAsync(service => service.GetBootstrapAsync());
        var cash = bootstrap.PaymentMethods.Single(item => item.Code == "CASH");
        var bank = bootstrap.PaymentMethods.Single(item => item.Code == "BANK");
        var unit = bootstrap.Units.Single(item => item.Code == "PC");
        var product = await host.CatalogAsync(service => service.SaveProductAsync(new SaveProductRequest(
            null,
            "PRINT-1",
            "Print Test Product",
            bootstrap.Categories.FirstOrDefault()?.Id,
            unit.Id,
            12_000,
            0,
            0,
            true,
            5_000,
            8_000)));
        var sale = await host.SalesAsync(service => service.CreateSaleAsync(new CreateSaleRequest(
            null,
            [new SaleLineRequest(product.Id, null, 1_000, null, 0)],
            0,
            [new TenderRequest(cash.Id, 12_000, null, null)],
            null)));

        var defaultJob = await host.PrintAsync(service => service.CreatePrintJobAsync(
            new CreatePrintJobRequest("SaleReceipt", sale.Id)));
        Assert.Equal("Pending", defaultJob.Status);
        Assert.Equal(1, defaultJob.Copies);
        Assert.Null(defaultJob.ReceiptTemplateId);
        Assert.Contains(sale.DocumentNumber, defaultJob.Payload);
        Assert.Contains("Print Test Product", defaultJob.Payload);
        Assert.Contains("120.00", defaultJob.Payload);
        Assert.DoesNotContain("{{", defaultJob.Payload);

        var templateA = await host.PrintAsync(service => service.SaveTemplateAsync(new SaveReceiptTemplateRequest(
            null,
            "SALE-UR-A",
            "Urdu Sale Template A",
            "SaleReceipt",
            "ur",
            80,
            "<html>{{StoreName}}|{{DocumentNumber}}|{{GrandTotal}}|{{HeaderText}}|{{Items}}|{{Payments}}|{{FooterText}}</html>",
            "Urdu Header",
            "Urdu Footer",
            true,
            true)));
        Assert.True(templateA.IsDefault);
        var templateB = await host.PrintAsync(service => service.SaveTemplateAsync(new SaveReceiptTemplateRequest(
            null,
            "SALE-UR-B",
            "Urdu Sale Template B",
            "SaleReceipt",
            "ur",
            58,
            "{\"body\":\"<html>{{StoreName}}|{{DocumentNumber}}|{{GrandTotal}}|{{HeaderText}}|{{Items}}|{{Payments}}|{{FooterText}}</html>\"}",
            "Header B",
            "Footer B",
            true,
            true)));
        Assert.True(templateB.IsDefault);
        var templates = await host.PrintAsync(service => service.GetTemplatesAsync());
        Assert.False(templates.Single(item => item.Id == templateA.Id).IsDefault);
        Assert.True(templates.Single(item => item.Id == templateB.Id).IsDefault);

        var duplicate = await Assert.ThrowsAsync<AppException>(() => host.PrintAsync(service => service.SaveTemplateAsync(
            new SaveReceiptTemplateRequest(
                null,
                "SALE-UR-A",
                "Duplicate",
                "SaleReceipt",
                "ur",
                80,
                "{}",
                null,
                null,
                false,
                true))));
        Assert.Equal("template_code_exists", duplicate.Code);

        var customJob = await host.PrintAsync(service => service.CreatePrintJobAsync(new CreatePrintJobRequest(
            "SaleReceipt",
            sale.Id,
            templateB.Id,
            "ur",
            2,
            "Thermal-1")));
        Assert.Equal(templateB.Id, customJob.ReceiptTemplateId);
        Assert.Equal("ur", customJob.LanguageCode);
        Assert.Equal(2, customJob.Copies);
        Assert.Equal("Thermal-1", customJob.PrinterName);
        Assert.Contains("Header B", customJob.Payload);
        Assert.Contains("Footer B", customJob.Payload);
        Assert.Contains(sale.DocumentNumber, customJob.Payload);
        Assert.Contains("120.00", customJob.Payload);
        Assert.DoesNotContain("{{", customJob.Payload);

        var printing = await host.PrintAsync(service => service.UpdatePrintJobStatusAsync(
            customJob.Id,
            new UpdatePrintJobStatusRequest("Printing")));
        Assert.Equal("Printing", printing.Status);
        Assert.Equal(1, printing.AttemptCount);
        var printed = await host.PrintAsync(service => service.UpdatePrintJobStatusAsync(
            customJob.Id,
            new UpdatePrintJobStatusRequest("Printed")));
        Assert.Equal("Printed", printed.Status);
        Assert.Equal(1, printed.AttemptCount);
        Assert.NotNull(printed.PrintedAtUtc);
        var invalidTransition = await Assert.ThrowsAsync<AppException>(() => host.PrintAsync(service =>
            service.UpdatePrintJobStatusAsync(customJob.Id, new UpdatePrintJobStatusRequest("Failed", "Too late"))));
        Assert.Equal("print_job_status_invalid", invalidTransition.Code);

        var retryJob = await host.PrintAsync(service => service.CreatePrintJobAsync(
            new CreatePrintJobRequest("SaleReceipt", sale.Id, templateB.Id, "ur")));
        var failed = await host.PrintAsync(service => service.UpdatePrintJobStatusAsync(
            retryJob.Id,
            new UpdatePrintJobStatusRequest("Failed", "Paper out")));
        Assert.Equal("Failed", failed.Status);
        Assert.Equal(0, failed.AttemptCount);
        Assert.Equal("Paper out", failed.LastError);
        var retried = await host.PrintAsync(service => service.UpdatePrintJobStatusAsync(
            retryJob.Id,
            new UpdatePrintJobStatusRequest("Printing")));
        Assert.Equal(1, retried.AttemptCount);
        Assert.Null(retried.LastError);
        var retriedPrinted = await host.PrintAsync(service => service.UpdatePrintJobStatusAsync(
            retryJob.Id,
            new UpdatePrintJobStatusRequest("Printed")));
        Assert.Equal(1, retriedPrinted.AttemptCount);

        var jobsForSale = await host.PrintAsync(service => service.GetPrintJobsAsync(sale.Id));
        Assert.Equal(3, jobsForSale.Count);

        var customer = await host.PartyAsync(service => service.SaveCustomerAsync(
            new SavePartyRequest(null, null, "Print Payment Customer", null, null, 0, true)));
        var receipt = await host.PartyAsync(service => service.ReceiveCustomerPaymentAsync(
            new PartyPaymentRequest(customer.Id, bank.Id, 2_500, "PRINT-BANK-1", null)));
        var paymentJob = await host.PrintAsync(service => service.CreatePrintJobAsync(
            new CreatePrintJobRequest("PaymentReceipt", receipt.PaymentId, LanguageCode: "en")));
        Assert.Contains("Print Payment Customer", paymentJob.Payload);
        Assert.Contains("25.00", paymentJob.Payload);

        await host.PrintAsync(service => service.DeleteTemplateAsync(templateB.Id));
        var afterDelete = await host.PrintAsync(service => service.GetTemplatesAsync());
        Assert.DoesNotContain(afterDelete, item => item.Id == templateB.Id);
        var deletedSelection = await Assert.ThrowsAsync<AppException>(() => host.PrintAsync(service =>
            service.CreatePrintJobAsync(new CreatePrintJobRequest("SaleReceipt", sale.Id, templateB.Id))));
        Assert.Equal("print_template_invalid", deletedSelection.Code);

        var invalidCopies = await Assert.ThrowsAsync<AppException>(() => host.PrintAsync(service =>
            service.CreatePrintJobAsync(new CreatePrintJobRequest("SaleReceipt", sale.Id, Copies: 0))));
        Assert.Equal("print_copies_invalid", invalidCopies.Code);
    }
}
