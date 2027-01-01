using System.Globalization;
using KiryanaPOS.Application.Abstractions;
using KiryanaPOS.Application.Common;
using KiryanaPOS.Contracts.Reports;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Services;

public sealed class ReportService : IReportService
{
    private readonly KiryanaDbContext _db;

    public ReportService(KiryanaDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var storeId = context.Store.Id;
        var branchId = context.Branch.Id;
        var timeZone = context.Store.TimeZoneId;
        var today = context.BusinessDate;
        var dayStart = BusinessTime.StartOfDayUtc(today, timeZone);
        var dayEnd = BusinessTime.EndOfDayExclusiveUtc(today, timeZone);
        var monthStartDate = new DateOnly(today.Year, today.Month, 1);
        var monthStart = BusinessTime.StartOfDayUtc(monthStartDate, timeZone);
        var monthEnd = BusinessTime.EndOfDayExclusiveUtc(monthStartDate.AddMonths(1).AddDays(-1), timeZone);

        var todaySales = await _db.Sales
            .Where(sale => sale.StoreId == storeId && sale.SaleDateUtc >= dayStart && sale.SaleDateUtc < dayEnd)
            .Select(sale => new { sale.GrandTotalPaisa })
            .ToListAsync(cancellationToken);
        var todayReturns = await _db.SaleReturns
            .Where(item => item.StoreId == storeId && item.Status == ReturnStatus.Posted && item.ReturnDateUtc >= dayStart && item.ReturnDateUtc < dayEnd)
            .Select(item => new { item.GrandTotalPaisa })
            .ToListAsync(cancellationToken);

        var monthSales = await _db.Sales
            .Where(sale => sale.StoreId == storeId && sale.SaleDateUtc >= monthStart && sale.SaleDateUtc < monthEnd)
            .Select(sale => new
            {
                sale.SubtotalPaisa,
                sale.LineDiscountTotalPaisa,
                sale.InvoiceDiscountPaisa,
                sale.CostOfGoodsSoldPaisa
            })
            .ToListAsync(cancellationToken);
        var monthReturns = await _db.SaleReturns
            .Where(item => item.StoreId == storeId && item.Status == ReturnStatus.Posted && item.ReturnDateUtc >= monthStart && item.ReturnDateUtc < monthEnd)
            .Select(item => new { item.SubtotalPaisa, item.InventoryCostRestoredPaisa })
            .ToListAsync(cancellationToken);

        long monthRevenue = 0;
        long monthCogs = 0;
        foreach (var sale in monthSales)
        {
            monthRevenue = checked(monthRevenue + sale.SubtotalPaisa - sale.LineDiscountTotalPaisa - sale.InvoiceDiscountPaisa);
            monthCogs = checked(monthCogs + sale.CostOfGoodsSoldPaisa);
        }

        foreach (var item in monthReturns)
        {
            monthRevenue = checked(monthRevenue - item.SubtotalPaisa);
            monthCogs = checked(monthCogs - item.InventoryCostRestoredPaisa);
        }

        var openSession = await _db.CashSessions
            .Where(session => session.BranchId == branchId && session.Status == CashSessionStatus.Open)
            .OrderByDescending(session => session.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        var cashInDrawer = openSession is not null
            ? await PostingSupport.ExpectedCashAsync(_db, openSession, cancellationToken)
            : 0;

        var receivables = await _db.Customers
            .Where(customer => customer.StoreId == storeId && !customer.IsDeleted && customer.BalancePaisa > 0)
            .Select(customer => customer.BalancePaisa)
            .ToListAsync(cancellationToken);
        var payables = await _db.Suppliers
            .Where(supplier => supplier.StoreId == storeId && !supplier.IsDeleted && supplier.BalancePaisa > 0)
            .Select(supplier => supplier.BalancePaisa)
            .ToListAsync(cancellationToken);

        var (inventoryValue, lowStockItems, lowStockCount) = await GetInventoryPositionAsync(storeId, branchId, cancellationToken);
        var recentSales = await _db.Sales
            .Where(sale => sale.StoreId == storeId)
            .OrderByDescending(sale => sale.SaleDateUtc)
            .ThenByDescending(sale => sale.Id)
            .Take(8)
            .Select(sale => new DashboardSaleDto(
                sale.Id,
                sale.DocumentNumber,
                sale.SaleDateUtc,
                _db.Customers.Where(customer => customer.Id == sale.CustomerId).Select(customer => customer.Name).FirstOrDefault(),
                sale.GrandTotalPaisa,
                sale.CreditPaisa,
                sale.Status.ToString()))
            .ToListAsync(cancellationToken);
        var topProducts = await GetTopProductsAsync(storeId, monthStart, monthEnd, 5, cancellationToken);

        return new DashboardDto(
            today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            checked(todaySales.Sum(item => item.GrandTotalPaisa)),
            checked(todayReturns.Sum(item => item.GrandTotalPaisa)),
            todaySales.Count,
            monthRevenue,
            checked(monthRevenue - monthCogs),
            checked(receivables.Sum()),
            checked(payables.Sum()),
            inventoryValue,
            lowStockCount,
            cashInDrawer,
            openSession is not null,
            recentSales,
            lowStockItems,
            topProducts);
    }

    public async Task<ReportOverviewDto> GetReportAsync(DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default)
    {
        if (fromDate > toDate)
        {
            throw AppException.Validation("date_range_invalid", "The start date must be on or before the end date.");
        }

        if (toDate.DayNumber - fromDate.DayNumber > 3660)
        {
            throw AppException.Validation("date_range_too_large", "The report date range may not exceed ten years.");
        }

        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var storeId = context.Store.Id;
        var branchId = context.Branch.Id;
        var timeZone = context.Store.TimeZoneId;
        var startUtc = BusinessTime.StartOfDayUtc(fromDate, timeZone);
        var endUtc = BusinessTime.EndOfDayExclusiveUtc(toDate, timeZone);

        var sales = await _db.Sales
            .Where(sale => sale.StoreId == storeId && sale.SaleDateUtc >= startUtc && sale.SaleDateUtc < endUtc)
            .Select(sale => new
            {
                sale.SaleDateUtc,
                sale.GrandTotalPaisa,
                sale.SubtotalPaisa,
                sale.LineDiscountTotalPaisa,
                sale.InvoiceDiscountPaisa,
                sale.CostOfGoodsSoldPaisa
            })
            .ToListAsync(cancellationToken);
        var returns = await _db.SaleReturns
            .Where(item => item.StoreId == storeId && item.Status == ReturnStatus.Posted && item.ReturnDateUtc >= startUtc && item.ReturnDateUtc < endUtc)
            .Select(item => new
            {
                item.ReturnDateUtc,
                item.GrandTotalPaisa,
                item.SubtotalPaisa,
                item.InventoryCostRestoredPaisa
            })
            .ToListAsync(cancellationToken);

        long totalSales = 0;
        long totalReturns = 0;
        long netRevenue = 0;
        long totalCogs = 0;
        var daily = new Dictionary<DateOnly, DayAccumulator>();
        DayAccumulator GetDay(DateOnly date)
        {
            if (!daily.TryGetValue(date, out var accumulator))
            {
                accumulator = new DayAccumulator();
                daily[date] = accumulator;
            }

            return accumulator;
        }

        foreach (var sale in sales)
        {
            var revenue = checked(sale.SubtotalPaisa - sale.LineDiscountTotalPaisa - sale.InvoiceDiscountPaisa);
            totalSales = checked(totalSales + sale.GrandTotalPaisa);
            netRevenue = checked(netRevenue + revenue);
            totalCogs = checked(totalCogs + sale.CostOfGoodsSoldPaisa);
            var day = GetDay(BusinessTime.ToBusinessDate(sale.SaleDateUtc, timeZone));
            day.SalesPaisa = checked(day.SalesPaisa + sale.GrandTotalPaisa);
            day.NetRevenuePaisa = checked(day.NetRevenuePaisa + revenue);
            day.CogsPaisa = checked(day.CogsPaisa + sale.CostOfGoodsSoldPaisa);
        }

        foreach (var item in returns)
        {
            totalReturns = checked(totalReturns + item.GrandTotalPaisa);
            netRevenue = checked(netRevenue - item.SubtotalPaisa);
            totalCogs = checked(totalCogs - item.InventoryCostRestoredPaisa);
            var day = GetDay(BusinessTime.ToBusinessDate(item.ReturnDateUtc, timeZone));
            day.ReturnsPaisa = checked(day.ReturnsPaisa + item.GrandTotalPaisa);
            day.NetRevenuePaisa = checked(day.NetRevenuePaisa - item.SubtotalPaisa);
            day.CogsPaisa = checked(day.CogsPaisa - item.InventoryCostRestoredPaisa);
        }

        // Posted expenses remain in period history after a later reversal. A reversal row in
        // its own date range carries the opposite sign so both periods net correctly.
        var expenses = await _db.Expenses
            .Where(expense => expense.StoreId == storeId && expense.ExpenseDateUtc >= startUtc && expense.ExpenseDateUtc < endUtc)
            .Select(expense => new { expense.AmountPaisa, expense.PaymentMethodId, IsReversal = expense.ReversalOfExpenseId != null })
            .ToListAsync(cancellationToken);
        var totalExpenses = checked(expenses.Sum(expense => expense.IsReversal ? -expense.AmountPaisa : expense.AmountPaisa));
        var grossProfit = checked(netRevenue - totalCogs);
        var netProfit = checked(grossProfit - totalExpenses);

        var dailyRows = new List<DailySalesDto>();
        void AddDailyRow(DateOnly date)
        {
            var accumulator = daily.GetValueOrDefault(date) ?? new DayAccumulator();
            dailyRows.Add(new DailySalesDto(
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                accumulator.SalesPaisa,
                accumulator.ReturnsPaisa,
                accumulator.NetRevenuePaisa,
                checked(accumulator.NetRevenuePaisa - accumulator.CogsPaisa)));
        }

        var totalDays = toDate.DayNumber - fromDate.DayNumber + 1;
        if (totalDays <= 120)
        {
            for (var date = fromDate; date <= toDate; date = date.AddDays(1))
            {
                AddDailyRow(date);
            }
        }
        else
        {
            foreach (var date in daily.Keys.OrderBy(date => date))
            {
                AddDailyRow(date);
            }
        }

        var payments = await _db.Payments
            .Where(payment => payment.StoreId == storeId && payment.PaidAtUtc >= startUtc && payment.PaidAtUtc < endUtc)
            .Select(payment => new { payment.PaymentMethodId, payment.Direction, payment.AmountPaisa })
            .ToListAsync(cancellationToken);
        var methods = await _db.PaymentMethods
            .Where(method => method.StoreId == storeId)
            .ToDictionaryAsync(method => method.Id, method => new { method.Name, method.SortOrder }, cancellationToken);
        var paymentSummary = new Dictionary<Guid, (long In, long Out)>();
        (long In, long Out) GetMethod(Guid id)
        {
            if (!paymentSummary.TryGetValue(id, out var summary))
            {
                summary = (0, 0);
                paymentSummary[id] = summary;
            }

            return summary;
        }

        foreach (var payment in payments)
        {
            var current = GetMethod(payment.PaymentMethodId);
            paymentSummary[payment.PaymentMethodId] = payment.Direction == PaymentDirection.MoneyIn
                ? (checked(current.In + payment.AmountPaisa), current.Out)
                : (current.In, checked(current.Out + payment.AmountPaisa));
        }

        foreach (var expense in expenses)
        {
            var current = GetMethod(expense.PaymentMethodId);
            paymentSummary[expense.PaymentMethodId] = expense.IsReversal
                ? (checked(current.In + expense.AmountPaisa), current.Out)
                : (current.In, checked(current.Out + expense.AmountPaisa));
        }

        var methodRows = paymentSummary
            .Select(pair =>
            {
                methods.TryGetValue(pair.Key, out var method);
                return new PaymentMethodSummaryDto(
                    method?.Name ?? string.Empty,
                    pair.Value.In,
                    pair.Value.Out,
                    checked(pair.Value.In - pair.Value.Out));
            })
            .OrderByDescending(row => row.MoneyInPaisa + row.MoneyOutPaisa)
            .ToList();

        var topProducts = await GetTopProductsAsync(storeId, startUtc, endUtc, 10, cancellationToken);

        var accountSums = await (
            from line in _db.JournalLines
            join entry in _db.JournalEntries on line.JournalEntryId equals entry.Id
            where entry.StoreId == storeId && entry.PostingDate <= toDate
            group line by line.AccountId
            into grouped
            select new { AccountId = grouped.Key, Debit = grouped.Sum(line => line.DebitPaisa), Credit = grouped.Sum(line => line.CreditPaisa) })
            .ToListAsync(cancellationToken);
        var accounts = await _db.Accounts
            .Where(account => account.StoreId == storeId && !account.IsDeleted)
            .ToDictionaryAsync(account => account.Id, cancellationToken);
        var trialBalance = accountSums
            .Select(sum =>
            {
                accounts.TryGetValue(sum.AccountId, out var account);
                var net = sum.Debit - sum.Credit;
                return new TrialBalanceRowDto(
                    account?.Code ?? string.Empty,
                    account?.Name ?? string.Empty,
                    account?.AccountType.ToString() ?? string.Empty,
                    net > 0 ? net : 0,
                    net < 0 ? -net : 0);
            })
            .Where(row => row.DebitBalancePaisa != 0 || row.CreditBalancePaisa != 0)
            .OrderBy(row => row.Code, StringComparer.Ordinal)
            .ToList();

        var periodAccountSums = await (
            from line in _db.JournalLines
            join entry in _db.JournalEntries on line.JournalEntryId equals entry.Id
            where entry.StoreId == storeId && entry.PostingDate >= fromDate && entry.PostingDate <= toDate
            group line by line.AccountId
            into grouped
            select new { AccountId = grouped.Key, Debit = grouped.Sum(line => line.DebitPaisa), Credit = grouped.Sum(line => line.CreditPaisa) })
            .ToListAsync(cancellationToken);
        var periodAccountMap = periodAccountSums.ToDictionary(item => item.AccountId);
        var incomeStatement = accounts.Values
            .Where(account => account.AccountType is AccountType.Income or AccountType.Expense)
            .Select(account =>
            {
                periodAccountMap.TryGetValue(account.Id, out var sums);
                var balance = account.AccountType == AccountType.Income
                    ? (sums?.Credit ?? 0) - (sums?.Debit ?? 0)
                    : (sums?.Debit ?? 0) - (sums?.Credit ?? 0);
                return new FinancialStatementRowDto(account.Code, account.Name, account.AccountType.ToString(), balance);
            })
            .Where(row => row.BalancePaisa != 0)
            .OrderBy(row => row.AccountType, StringComparer.Ordinal)
            .ThenBy(row => row.Code, StringComparer.Ordinal)
            .ToList();
        var totalIncome = incomeStatement.Where(row => row.AccountType == AccountType.Income.ToString()).Sum(row => row.BalancePaisa);
        var totalStatementExpenses = incomeStatement.Where(row => row.AccountType == AccountType.Expense.ToString()).Sum(row => row.BalancePaisa);
        var netIncome = checked(totalIncome - totalStatementExpenses);
        var balanceSheet = accountSums
            .Where(sum => accounts.TryGetValue(sum.AccountId, out var account)
                && account.AccountType is AccountType.Asset or AccountType.Liability or AccountType.Equity)
            .Select(sum =>
            {
                var account = accounts[sum.AccountId];
                var amount = account.NormalBalance == NormalBalance.Debit
                    ? sum.Debit - sum.Credit
                    : sum.Credit - sum.Debit;
                return new FinancialStatementRowDto(account.Code, account.Name, account.AccountType.ToString(), amount);
            })
            .Where(row => row.BalancePaisa != 0)
            .OrderBy(row => row.AccountType, StringComparer.Ordinal)
            .ThenBy(row => row.Code, StringComparer.Ordinal)
            .ToList();
        var balanceSheetEarnings = accountSums.Where(sum => accounts.TryGetValue(sum.AccountId, out var account)
                && account.AccountType is AccountType.Income or AccountType.Expense)
            .Sum(sum => sum.Credit - sum.Debit);
        if (balanceSheetEarnings != 0)
            balanceSheet.Add(new FinancialStatementRowDto("", "Current earnings", AccountType.Equity.ToString(), balanceSheetEarnings));
        var totalAssets = balanceSheet.Where(row => row.AccountType == AccountType.Asset.ToString()).Sum(row => row.BalancePaisa);
        var totalLiabilities = balanceSheet.Where(row => row.AccountType == AccountType.Liability.ToString()).Sum(row => row.BalancePaisa);
        var totalEquity = balanceSheet.Where(row => row.AccountType == AccountType.Equity.ToString()).Sum(row => row.BalancePaisa);
        var financialStatements = new FinancialStatementsDto(incomeStatement, balanceSheet, totalIncome,
            totalStatementExpenses, netIncome, totalAssets, totalLiabilities, totalEquity);

        var customerBalances = await _db.Customers
            .Where(customer => customer.StoreId == storeId && !customer.IsDeleted && customer.BalancePaisa != 0)
            .OrderByDescending(customer => customer.BalancePaisa)
            .Select(customer => new { customer.Name, customer.Phone, customer.BalancePaisa })
            .ToListAsync(cancellationToken);
        var supplierBalances = await _db.Suppliers
            .Where(supplier => supplier.StoreId == storeId && !supplier.IsDeleted && supplier.BalancePaisa != 0)
            .OrderByDescending(supplier => supplier.BalancePaisa)
            .Select(supplier => new { supplier.Name, supplier.Phone, supplier.BalancePaisa })
            .ToListAsync(cancellationToken);
        var partyBalances = customerBalances
            .Select(item => new PartyBalanceDto("Customer", item.Name, item.Phone, item.BalancePaisa))
            .Concat(supplierBalances.Select(item => new PartyBalanceDto("Supplier", item.Name, item.Phone, item.BalancePaisa)))
            .ToList();

        var (inventoryValue, _, _) = await GetInventoryPositionAsync(storeId, branchId, cancellationToken);
        var receivables = await _db.Customers
            .Where(customer => customer.StoreId == storeId && !customer.IsDeleted && customer.BalancePaisa > 0)
            .Select(customer => customer.BalancePaisa)
            .ToListAsync(cancellationToken);
        var payables = await _db.Suppliers
            .Where(supplier => supplier.StoreId == storeId && !supplier.IsDeleted && supplier.BalancePaisa > 0)
            .Select(supplier => supplier.BalancePaisa)
            .ToListAsync(cancellationToken);

        return new ReportOverviewDto(
            fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            totalSales,
            totalReturns,
            netRevenue,
            totalCogs,
            grossProfit,
            totalExpenses,
            netProfit,
            inventoryValue,
            checked(receivables.Sum()),
            checked(payables.Sum()),
            dailyRows,
            methodRows,
            topProducts,
            trialBalance,
            partyBalances,
            financialStatements);
    }

    public async Task<StockReportDto> GetStockReportAsync(CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var storeId = context.Store.Id;
        var branchId = context.Branch.Id;
        var products = await _db.Products
            .Where(product => product.StoreId == storeId && !product.IsDeleted && product.IsActive && product.IsStockTracked)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == branchId)
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);
        var units = await _db.Units.ToDictionaryAsync(unit => unit.Id, unit => unit.Name, cancellationToken);

        var rows = new List<StockReportRowDto>(products.Count);
        long totalValue = 0;
        foreach (var product in products)
        {
            balances.TryGetValue(product.Id, out var balance);
            var quantity = balance?.QuantityMilli ?? 0;
            var averageCost = balance?.AverageCostMicroPaisa ?? 0;
            var reorder = balance?.ReorderLevelMilli ?? 0;
            var value = WeightedAverageCost.ValuePaisa(quantity, averageCost);
            totalValue = checked(totalValue + value);
            rows.Add(new StockReportRowDto(
                product.Id,
                product.Sku,
                product.Name,
                units.GetValueOrDefault(product.BaseUnitId, string.Empty),
                quantity,
                averageCost,
                value,
                reorder,
                PostingSupport.IsLowStock(true, quantity, reorder)));
        }

        return new StockReportDto(rows, totalValue);
    }

    public async Task<SlowMovingStockReportDto> GetSlowMovingStockReportAsync(int days = 90, CancellationToken cancellationToken = default)
    {
        var boundedDays = Math.Clamp(days, 1, 3650);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var storeId = context.Store.Id;
        var branchId = context.Branch.Id;
        var products = await _db.Products
            .Where(product => product.StoreId == storeId && !product.IsDeleted && product.IsActive && product.IsStockTracked)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == branchId)
            .ToDictionaryAsync(balance => balance.ProductId, cancellationToken);
        var units = await _db.Units.ToDictionaryAsync(unit => unit.Id, unit => unit.Name, cancellationToken);
        var lastSales = await (
                from sale in _db.Sales
                join item in _db.SaleItems on sale.Id equals item.SaleId
                where sale.StoreId == storeId && sale.BranchId == branchId && sale.Status == SaleStatus.Posted
                group sale by item.ProductId
                into grouped
                select new { ProductId = grouped.Key, LastSoldAtUtc = grouped.Max(sale => sale.SaleDateUtc) })
            .ToDictionaryAsync(item => item.ProductId, item => (DateTimeOffset?)item.LastSoldAtUtc, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var cutoff = now.AddDays(-boundedDays);
        var rows = new List<SlowMovingStockDto>();
        long totalValue = 0;
        foreach (var product in products)
        {
            if (!balances.TryGetValue(product.Id, out var balance) || balance.QuantityMilli <= 0)
            {
                continue;
            }

            if (lastSales.TryGetValue(product.Id, out var lastSold) && lastSold is { } soldAt && soldAt > cutoff)
            {
                continue;
            }

            var value = WeightedAverageCost.ValuePaisa(balance.QuantityMilli, balance.AverageCostMicroPaisa);
            totalValue = checked(totalValue + value);
            int? ageDays = lastSold is { } stamp
                ? Math.Max(0, (int)Math.Floor((now - stamp).TotalDays))
                : null;
            rows.Add(new SlowMovingStockDto(
                product.Id,
                product.Sku,
                product.Name,
                units.GetValueOrDefault(product.BaseUnitId, string.Empty),
                balance.QuantityMilli,
                value,
                balance.ReorderLevelMilli,
                lastSold,
                ageDays));
        }

        return new SlowMovingStockReportDto(boundedDays, rows.Count, totalValue, rows);
    }

    public async Task<PartyStatementDto> GetCustomerStatementAsync(
        Guid customerId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        ValidateStatementRange(fromDate, toDate);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var customer = await _db.Customers.FirstOrDefaultAsync(
            item => item.Id == customerId && item.StoreId == context.Store.Id && !item.IsDeleted,
            cancellationToken) ?? throw AppException.NotFound("Customer was not found.");
        var startUtc = BusinessTime.StartOfDayUtc(fromDate, context.Store.TimeZoneId);
        var endUtc = BusinessTime.EndOfDayExclusiveUtc(toDate, context.Store.TimeZoneId);
        var openingRows = await _db.CustomerLedgerEntries
            .Where(item => item.StoreId == context.Store.Id
                           && item.CustomerId == customerId
                           && item.EntryDateUtc < startUtc)
            .Select(item => new { item.DebitPaisa, item.CreditPaisa })
            .ToListAsync(cancellationToken);
        long opening = 0;
        foreach (var row in openingRows)
        {
            opening = checked(opening + row.DebitPaisa - row.CreditPaisa);
        }

        var rows = await _db.CustomerLedgerEntries
            .Where(item => item.StoreId == context.Store.Id
                           && item.CustomerId == customerId
                           && item.EntryDateUtc >= startUtc
                           && item.EntryDateUtc < endUtc)
            .OrderBy(item => item.EntryDateUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var running = opening;
        var lines = new List<PartyStatementLineDto>(rows.Count);
        foreach (var item in rows)
        {
            running = checked(running + item.DebitPaisa - item.CreditPaisa);
            lines.Add(new PartyStatementLineDto(
                item.EntryDateUtc,
                item.EntryType.ToString(),
                item.DocumentType?.ToString(),
                item.DocumentNumber,
                item.Notes,
                item.DebitPaisa,
                item.CreditPaisa,
                running));
        }

        var closing = running;
        return new PartyStatementDto(
            "Customer",
            customer.Id,
            customer.Code,
            customer.Name,
            customer.Phone,
            customer.AddressLine1,
            fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            opening,
            closing,
            lines);
    }

    public async Task<PartyStatementDto> GetSupplierStatementAsync(
        Guid supplierId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        ValidateStatementRange(fromDate, toDate);
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(
            item => item.Id == supplierId && item.StoreId == context.Store.Id && !item.IsDeleted,
            cancellationToken) ?? throw AppException.NotFound("Supplier was not found.");
        var startUtc = BusinessTime.StartOfDayUtc(fromDate, context.Store.TimeZoneId);
        var endUtc = BusinessTime.EndOfDayExclusiveUtc(toDate, context.Store.TimeZoneId);
        var openingRows = await _db.SupplierLedgerEntries
            .Where(item => item.StoreId == context.Store.Id
                           && item.SupplierId == supplierId
                           && item.EntryDateUtc < startUtc)
            .Select(item => new { item.DebitPaisa, item.CreditPaisa })
            .ToListAsync(cancellationToken);
        long opening = 0;
        foreach (var row in openingRows)
        {
            opening = checked(opening + row.CreditPaisa - row.DebitPaisa);
        }

        var rows = await _db.SupplierLedgerEntries
            .Where(item => item.StoreId == context.Store.Id
                           && item.SupplierId == supplierId
                           && item.EntryDateUtc >= startUtc
                           && item.EntryDateUtc < endUtc)
            .OrderBy(item => item.EntryDateUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var running = opening;
        var lines = new List<PartyStatementLineDto>(rows.Count);
        foreach (var item in rows)
        {
            running = checked(running + item.CreditPaisa - item.DebitPaisa);
            lines.Add(new PartyStatementLineDto(
                item.EntryDateUtc,
                item.EntryType.ToString(),
                item.DocumentType?.ToString(),
                item.DocumentNumber,
                item.Notes,
                item.DebitPaisa,
                item.CreditPaisa,
                running));
        }

        var closing = running;
        return new PartyStatementDto(
            "Supplier",
            supplier.Id,
            supplier.Code,
            supplier.Name,
            supplier.Phone,
            supplier.AddressLine1,
            fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            opening,
            closing,
            lines);
    }

    public async Task<EndOfDayReportDto> GetEndOfDayReportAsync(
        DateOnly businessDate,
        CancellationToken cancellationToken = default)
    {
        var context = await PostingSupport.ResolveContextAsync(_db, cancellationToken);
        var storeId = context.Store.Id;
        var branchId = context.Branch.Id;
        var timeZone = context.Store.TimeZoneId;
        var dayStart = BusinessTime.StartOfDayUtc(businessDate, timeZone);
        var dayEnd = BusinessTime.EndOfDayExclusiveUtc(businessDate, timeZone);

        var sales = await _db.Sales
            .Where(item => item.StoreId == storeId && item.BranchId == branchId
                           && item.SaleDateUtc >= dayStart && item.SaleDateUtc < dayEnd)
            .Select(item => new
            {
                item.SubtotalPaisa,
                item.LineDiscountTotalPaisa,
                item.InvoiceDiscountPaisa,
                item.GrandTotalPaisa,
                item.CostOfGoodsSoldPaisa
            })
            .ToListAsync(cancellationToken);
        var returns = await _db.SaleReturns
            .Where(item => item.StoreId == storeId && item.BranchId == branchId
                           && item.Status == ReturnStatus.Posted
                           && item.ReturnDateUtc >= dayStart && item.ReturnDateUtc < dayEnd)
            .Select(item => new { item.SubtotalPaisa, item.GrandTotalPaisa, item.InventoryCostRestoredPaisa })
            .ToListAsync(cancellationToken);
        long salesTotal = checked(sales.Sum(item => item.GrandTotalPaisa));
        long returnsTotal = checked(returns.Sum(item => item.GrandTotalPaisa));
        long netRevenue = checked(
            sales.Sum(item => item.SubtotalPaisa - item.LineDiscountTotalPaisa - item.InvoiceDiscountPaisa)
            - returns.Sum(item => item.SubtotalPaisa));
        long cogs = checked(
            sales.Sum(item => item.CostOfGoodsSoldPaisa)
            - returns.Sum(item => item.InventoryCostRestoredPaisa));
        long grossProfit = checked(netRevenue - cogs);

        var expenses = await _db.Expenses
            .Where(item => item.StoreId == storeId && item.BranchId == branchId
                           && item.ExpenseDateUtc >= dayStart && item.ExpenseDateUtc < dayEnd)
            .OrderByDescending(item => item.ExpenseDateUtc)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        long expensesTotal = 0;
        foreach (var expense in expenses)
        {
            expensesTotal = checked(expensesTotal + (expense.ReversalOfExpenseId is null ? expense.AmountPaisa : -expense.AmountPaisa));
        }

        var netProfit = checked(grossProfit - expensesTotal);
        var expenseCategoryNames = await _db.ExpenseCategories
            .Where(item => item.StoreId == storeId)
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var methodRows = await _db.PaymentMethods
            .Where(item => item.StoreId == storeId)
            .ToDictionaryAsync(item => item.Id, item => new { item.Name, item.SortOrder }, cancellationToken);
        var expenseRows = expenses.Select(item => new EndOfDayExpenseDto(
            item.Id,
            item.DocumentNumber,
            expenseCategoryNames.GetValueOrDefault(item.ExpenseCategoryId, string.Empty),
            methodRows.TryGetValue(item.PaymentMethodId, out var expenseMethod) ? expenseMethod.Name : string.Empty,
            item.Description,
            item.AmountPaisa,
            item.ReversalOfExpenseId is not null)).ToList();

        var payments = await _db.Payments
            .Where(item => item.StoreId == storeId && item.BranchId == branchId
                           && item.PaidAtUtc >= dayStart && item.PaidAtUtc < dayEnd)
            .Select(item => new { item.PaymentMethodId, item.Direction, item.AmountPaisa })
            .ToListAsync(cancellationToken);
        var methodSummary = new Dictionary<Guid, (long In, long Out)>();
        (long In, long Out) GetSummary(Guid methodId)
        {
            if (!methodSummary.TryGetValue(methodId, out var value))
            {
                value = (0, 0);
                methodSummary[methodId] = value;
            }

            return value;
        }

        foreach (var payment in payments)
        {
            var current = GetSummary(payment.PaymentMethodId);
            methodSummary[payment.PaymentMethodId] = payment.Direction == PaymentDirection.MoneyIn
                ? (checked(current.In + payment.AmountPaisa), current.Out)
                : (current.In, checked(current.Out + payment.AmountPaisa));
        }

        foreach (var expense in expenses)
        {
            var current = GetSummary(expense.PaymentMethodId);
            methodSummary[expense.PaymentMethodId] = expense.ReversalOfExpenseId is not null
                ? (checked(current.In + expense.AmountPaisa), current.Out)
                : (current.In, checked(current.Out + expense.AmountPaisa));
        }

        var paymentMethods = methodSummary
            .Select(pair => new PaymentMethodSummaryDto(
                methodRows.TryGetValue(pair.Key, out var method) ? method.Name : string.Empty,
                pair.Value.In,
                pair.Value.Out,
                checked(pair.Value.In - pair.Value.Out)))
            .OrderByDescending(row => row.MoneyInPaisa + row.MoneyOutPaisa)
            .ToList();

        var cashSession = await _db.CashSessions
            .Where(item => item.StoreId == storeId && item.BranchId == branchId
                           && item.OpenedAtUtc < dayEnd
                           && (item.ClosedAtUtc == null || item.ClosedAtUtc >= dayStart))
            .OrderByDescending(item => item.OpenedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        var cashTransactions = await _db.CashTransactions
            .Where(item => item.StoreId == storeId && item.BranchId == branchId
                           && item.OccurredAtUtc >= dayStart && item.OccurredAtUtc < dayEnd)
            .Select(item => new { item.Direction, item.AmountPaisa })
            .ToListAsync(cancellationToken);
        var cashIn = checked(cashTransactions.Where(item => item.Direction == CashFlowDirection.In).Sum(item => item.AmountPaisa));
        var cashOut = checked(cashTransactions.Where(item => item.Direction == CashFlowDirection.Out).Sum(item => item.AmountPaisa));
        long expectedCash = 0;
        if (cashSession is not null)
        {
            var sessionTransactions = await _db.CashTransactions
                .Where(item => item.CashSessionId == cashSession.Id && item.OccurredAtUtc < dayEnd)
                .Select(item => new { item.Direction, item.AmountPaisa })
                .ToListAsync(cancellationToken);
            expectedCash = checked(
                sessionTransactions.Where(item => item.Direction == CashFlowDirection.In).Sum(item => item.AmountPaisa)
                - sessionTransactions.Where(item => item.Direction == CashFlowDirection.Out).Sum(item => item.AmountPaisa));
        }

        var receivables = await _db.Customers
            .Where(item => item.StoreId == storeId && !item.IsDeleted && item.BalancePaisa > 0)
            .SumAsync(item => item.BalancePaisa, cancellationToken);
        var payables = await _db.Suppliers
            .Where(item => item.StoreId == storeId && !item.IsDeleted && item.BalancePaisa > 0)
            .SumAsync(item => item.BalancePaisa, cancellationToken);
        var (inventoryValue, lowStockItems, lowStockCount) = await GetInventoryPositionAsync(storeId, branchId, cancellationToken);

        return new EndOfDayReportDto(
            businessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            context.Store.Name,
            context.Branch.Name,
            context.Operator.FullName,
            DateTimeOffset.UtcNow,
            cashSession?.Status == CashSessionStatus.Open,
            cashSession?.DocumentNumber,
            cashSession?.OpeningFloatPaisa ?? 0,
            cashIn,
            cashOut,
            expectedCash,
            sales.Count,
            returns.Count,
            salesTotal,
            returnsTotal,
            netRevenue,
            cogs,
            grossProfit,
            expensesTotal,
            netProfit,
            receivables,
            payables,
            inventoryValue,
            lowStockCount,
            paymentMethods,
            expenseRows,
            lowStockItems);
    }

    private static void ValidateStatementRange(DateOnly fromDate, DateOnly toDate)
    {
        if (fromDate > toDate)
        {
            throw AppException.Validation("date_range_invalid", "The start date must be on or before the end date.");
        }

        if (toDate.DayNumber - fromDate.DayNumber > 3660)
        {
            throw AppException.Validation("date_range_too_large", "The report date range may not exceed ten years.");
        }
    }

    private async Task<(long InventoryValue, IReadOnlyList<LowStockDto> LowStockItems, int LowStockCount)> GetInventoryPositionAsync(
        Guid storeId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var balances = await _db.StockBalances
            .Where(balance => balance.BranchId == branchId)
            .ToListAsync(cancellationToken);
        var products = await _db.Products
            .Where(product => product.StoreId == storeId && !product.IsDeleted)
            .ToListAsync(cancellationToken);
        var productById = products.ToDictionary(product => product.Id);
        var units = await _db.Units.ToDictionaryAsync(unit => unit.Id, unit => unit.Name, cancellationToken);

        long inventoryValue = 0;
        foreach (var balance in balances)
        {
            if (!productById.ContainsKey(balance.ProductId))
            {
                continue;
            }

            inventoryValue = checked(inventoryValue + WeightedAverageCost.ValuePaisa(balance.QuantityMilli, balance.AverageCostMicroPaisa));
        }

        var balanceByProduct = balances.ToDictionary(balance => balance.ProductId);
        var lowStock = new List<LowStockDto>();
        foreach (var product in products.Where(product => product.IsActive && product.IsStockTracked))
        {
            balanceByProduct.TryGetValue(product.Id, out var balance);
            var quantity = balance?.QuantityMilli ?? 0;
            var reorder = balance?.ReorderLevelMilli ?? 0;
            if (!PostingSupport.IsLowStock(true, quantity, reorder))
            {
                continue;
            }

            lowStock.Add(new LowStockDto(
                product.Id,
                product.Sku,
                product.Name,
                units.GetValueOrDefault(product.BaseUnitId, ""),
                quantity,
                reorder));
        }

        var ordered = lowStock.OrderBy(item => item.Name).ToList();
        return (inventoryValue, ordered.Take(8).ToList(), ordered.Count);
    }

    private async Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(
        Guid storeId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        int take,
        CancellationToken cancellationToken)
    {
        var soldRows = await (
            from sale in _db.Sales
            join item in _db.SaleItems on sale.Id equals item.SaleId
            where sale.StoreId == storeId && sale.SaleDateUtc >= startUtc && sale.SaleDateUtc < endUtc
            select new TopProductMovement(
                item.ProductId,
                item.ProductNameSnapshot,
                item.BaseQuantityMilli,
                item.NetRevenuePaisa))
            .ToListAsync(cancellationToken);
        var returnedRows = await (
            from saleReturn in _db.SaleReturns
            join item in _db.SaleReturnItems on saleReturn.Id equals item.SaleReturnId
            where saleReturn.StoreId == storeId
                  && saleReturn.Status == ReturnStatus.Posted
                  && saleReturn.ReturnDateUtc >= startUtc
                  && saleReturn.ReturnDateUtc < endUtc
            select new TopProductMovement(
                item.ProductId,
                item.ProductNameSnapshot,
                item.BaseQuantityMilli,
                item.NetRevenuePaisa))
            .ToListAsync(cancellationToken);
        var rows = soldRows.Concat(returnedRows).ToList();
        if (rows.Count == 0)
        {
            return [];
        }

        var productIds = rows.Select(row => row.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new { product.Id, product.Name, product.BaseUnitId })
            .ToDictionaryAsync(product => product.Id, cancellationToken);
        var unitIds = products.Values.Select(product => product.BaseUnitId).Distinct().ToList();
        var units = await _db.Units
            .Where(unit => unitIds.Contains(unit.Id))
            .ToDictionaryAsync(unit => unit.Id, unit => unit.Name, cancellationToken);

        var soldQuantities = soldRows
            .GroupBy(row => row.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.BaseQuantityMilli));
        var soldRevenue = soldRows
            .GroupBy(row => row.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.NetAmountPaisa));
        var returnedQuantities = returnedRows
            .GroupBy(row => row.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.BaseQuantityMilli));
        var returnedRevenue = returnedRows
            .GroupBy(row => row.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.NetAmountPaisa));

        return rows
            .GroupBy(row => row.ProductId)
            .Select(group =>
            {
                products.TryGetValue(group.Key, out var product);
                var name = product?.Name ?? group.First().ProductNameSnapshot;
                var unitName = product is not null ? units.GetValueOrDefault(product.BaseUnitId, string.Empty) : string.Empty;
                var netQuantity = checked(soldQuantities.GetValueOrDefault(group.Key) - returnedQuantities.GetValueOrDefault(group.Key));
                var netRevenue = checked(soldRevenue.GetValueOrDefault(group.Key) - returnedRevenue.GetValueOrDefault(group.Key));
                return new TopProductDto(name, unitName, netQuantity, netRevenue);
            })
            .OrderByDescending(item => item.RevenuePaisa)
            .ThenBy(item => item.ProductName)
            .Take(take)
            .ToList();
    }

    private sealed record TopProductMovement(Guid ProductId, string ProductNameSnapshot, long BaseQuantityMilli, long NetAmountPaisa);

    private sealed class DayAccumulator
    {
        public long SalesPaisa { get; set; }

        public long ReturnsPaisa { get; set; }

        public long NetRevenuePaisa { get; set; }

        public long CogsPaisa { get; set; }
    }
}
