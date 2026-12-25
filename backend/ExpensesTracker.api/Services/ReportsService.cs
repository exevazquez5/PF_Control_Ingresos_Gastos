using ExpensesTracker.api.Data;
using ExpensesTracker.api.DTOs.NewFolder;
using ExpensesTracker.api.Interfaces;
using ExpensesTracker.api.Models;
using Microsoft.EntityFrameworkCore;


namespace ExpensesTracker.api.Services
{
    public class ReportService : IReportService
    {
        private readonly AppDbContext _context;

        public ReportService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<MonthlySummaryDto>> GetMonthlySummaryAsync()
        {
            var incomes = await _context.Incomes
                .GroupBy(i => new { i.Date.Year, i.Date.Month })
                .Select(g => new {
                    g.Key.Year,
                    g.Key.Month,
                    Ingresos = g.Sum(i => i.Amount)
                })
                .ToListAsync();

            var cuotasPagadas = await _context.PagosCuotas
                .Where(pc => pc.Status == PagoCuotaStatus.Paid && (pc.AccountingDate ?? pc.PaidAt).HasValue && !pc.Expense.IsDeleted)
                .Where(q => !_context.CardStatementLineAllocations.Any(a => a.PagoCuotaId == q.Id
                    && a.StatementLine.Statement.UserId == q.Expense.UserId
                    && a.StatementLine.Statement.Payments.Any(p => p.PaidAt.Year == (q.AccountingDate ?? q.PaidAt)!.Value.Year
                        && p.PaidAt.Month == (q.AccountingDate ?? q.PaidAt)!.Value.Month)))
                .GroupBy(pc => new { Year = (pc.AccountingDate ?? pc.PaidAt)!.Value.Year, Month = (pc.AccountingDate ?? pc.PaidAt)!.Value.Month })
                .Select(g => new {
                    g.Key.Year,
                    g.Key.Month,
                    Gastos = g.Sum(pc => pc.MontoCuota)
                })
                .ToListAsync();

            var gastosDirectos = await _context.Expenses
                .Where(e => !_context.PagosCuotas.Any(pc => pc.ExpenseId == e.Id))
                .Where(e => !_context.CardStatementLineAllocations.Any(a => a.ExpenseId == e.Id && !a.PagoCuotaId.HasValue
                    && a.StatementLine.Statement.UserId == e.UserId
                    && a.StatementLine.Statement.Payments.Any(p => p.PaidAt.Year == e.Date.Year && p.PaidAt.Month == e.Date.Month)))
                .GroupBy(e => new { e.Date.Year, e.Date.Month })
                .Select(g => new {
                    g.Key.Year,
                    g.Key.Month,
                    Gastos = g.Sum(e => e.Amount)
                })
                .ToListAsync();

            var statementPayments = await StatementPaymentsByMonthAsync(null);
            var allData = incomes
                .Select(i => new { i.Year, i.Month, i.Ingresos, Gastos = 0m })
                .Concat(cuotasPagadas.Select(c => new { c.Year, c.Month, Ingresos = 0m, c.Gastos }))
                .Concat(gastosDirectos.Select(g => new { g.Year, g.Month, Ingresos = 0m, g.Gastos }))
                .Concat(statementPayments.Select(p => new { p.Year, p.Month, Ingresos = 0m, p.Gastos }));

            return allData
                .GroupBy(x => new { x.Year, x.Month })
                .Select(g => new MonthlySummaryDto
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Ingresos = g.Sum(x => x.Ingresos),
                    Gastos = g.Sum(x => x.Gastos)
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToList();
        }


        public async Task<List<MonthlySummaryDto>> GetMonthlySummaryByUserAsync(int userId)
        {
            var incomes = await _context.Incomes
                .Where(i => i.UserId == userId)
                .GroupBy(i => new { i.Date.Year, i.Date.Month })
                .Select(g => new {
                    g.Key.Year,
                    g.Key.Month,
                    Ingresos = g.Sum(i => i.Amount)
                })
                .ToListAsync();

            var cuotasPagadas = await _context.PagosCuotas
                .Where(pc => pc.Status == PagoCuotaStatus.Paid && (pc.AccountingDate ?? pc.PaidAt).HasValue && pc.Expense.UserId == userId && !pc.Expense.IsDeleted)
                .Where(q => !_context.CardStatementLineAllocations.Any(a => a.PagoCuotaId == q.Id
                    && a.StatementLine.Statement.UserId == userId
                    && a.StatementLine.Statement.Payments.Any(p => p.PaidAt.Year == (q.AccountingDate ?? q.PaidAt)!.Value.Year
                        && p.PaidAt.Month == (q.AccountingDate ?? q.PaidAt)!.Value.Month)))
                .GroupBy(pc => new { Year = (pc.AccountingDate ?? pc.PaidAt)!.Value.Year, Month = (pc.AccountingDate ?? pc.PaidAt)!.Value.Month })
                .Select(g => new {
                    g.Key.Year,
                    g.Key.Month,
                    Gastos = g.Sum(pc => pc.MontoCuota)
                })
                .ToListAsync();

            var gastosDirectos = await _context.Expenses
                .Where(e => e.UserId == userId && !_context.PagosCuotas.Any(pc => pc.ExpenseId == e.Id))
                .Where(e => !_context.CardStatementLineAllocations.Any(a => a.ExpenseId == e.Id && !a.PagoCuotaId.HasValue
                    && a.StatementLine.Statement.UserId == userId
                    && a.StatementLine.Statement.Payments.Any(p => p.PaidAt.Year == e.Date.Year && p.PaidAt.Month == e.Date.Month)))
                .GroupBy(e => new { e.Date.Year, e.Date.Month })
                .Select(g => new {
                    g.Key.Year,
                    g.Key.Month,
                    Gastos = g.Sum(e => e.Amount)
                })
                .ToListAsync();

            var statementPayments = await StatementPaymentsByMonthAsync(userId);
            var allData = incomes
                .Select(i => new { i.Year, i.Month, i.Ingresos, Gastos = 0m })
                .Concat(cuotasPagadas.Select(c => new { c.Year, c.Month, Ingresos = 0m, c.Gastos }))
                .Concat(gastosDirectos.Select(g => new { g.Year, g.Month, Ingresos = 0m, g.Gastos }))
                .Concat(statementPayments.Select(p => new { p.Year, p.Month, Ingresos = 0m, p.Gastos }));

            return allData
                .GroupBy(x => new { x.Year, x.Month })
                .Select(g => new MonthlySummaryDto
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Ingresos = g.Sum(x => x.Ingresos),
                    Gastos = g.Sum(x => x.Gastos)
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToList();
        }


        private Task<List<MonthlyStatementPayment>> StatementPaymentsByMonthAsync(int? userId) =>
            _context.CardStatementPayments
                .Where(p => !userId.HasValue || p.CardStatement.UserId == userId)
                .GroupBy(p => new { p.PaidAt.Year, p.PaidAt.Month })
                .Select(g => new MonthlyStatementPayment(g.Key.Year, g.Key.Month, g.Sum(p => p.Amount)))
                .ToListAsync();

        private record MonthlyStatementPayment(int Year, int Month, decimal Gastos);
    }

}
