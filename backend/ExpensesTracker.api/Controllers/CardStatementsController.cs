using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using ExpensesTracker.api.Data;
using ExpensesTracker.api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExpensesTracker.api.Controllers;

[ApiController]
[Authorize]
[Route("api/card-statements")]
public class CardStatementsController(AppDbContext db) : ControllerBase
{
    private int? CurrentUserId => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int? cardId)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var query = db.CardStatements.IgnoreQueryFilters().Where(s => s.UserId == userId);
        if (cardId.HasValue) query = query.Where(s => s.CreditCardId == cardId.Value);
        var statements = await query.Include(s => s.CreditCard)
            .Include(s => s.Lines).ThenInclude(l => l.Allocations).ThenInclude(a => a.Expense)
            .Include(s => s.Lines).ThenInclude(l => l.Allocations).ThenInclude(a => a.PagoCuota)
            .Include(s => s.Payments)
            .OrderByDescending(s => s.ClosingDate).ToListAsync();
        var expenseIds = statements.SelectMany(s => s.Lines).SelectMany(l => l.Allocations).Where(a => a.ExpenseId.HasValue).Select(a => a.ExpenseId!.Value).Distinct().ToList();
        var installmentExpenseIds = (await db.PagosCuotas.Where(q => expenseIds.Contains(q.ExpenseId)).Select(q => q.ExpenseId).Distinct().ToListAsync()).ToHashSet();
        return Ok(statements.Select(s => new
        {
            s.Id, s.CreditCardId, CardName = s.CreditCard.Name, s.ClosingDate, s.DueDate,
            s.PreviousBalance, s.TotalDue, s.SourceFileName,
            TotalPaid = s.Payments.Sum(p => p.Amount),
            OutstandingBalance = s.TotalDue.HasValue ? (decimal?)Math.Max(0m, s.TotalDue.Value - s.Payments.Sum(p => p.Amount)) : null,
            PaymentStatus = !s.TotalDue.HasValue ? "NoAmount" : s.Payments.Sum(p => p.Amount) >= s.TotalDue.Value ? "Paid" : s.Payments.Sum(p => p.Amount) > 0 ? "Partial" : "Pending",
            Payments = s.Payments.OrderBy(p => p.PaidAt).Select(p => new { p.Id, p.Amount, p.PaidAt, p.Note }),
            Lines = s.Lines.OrderBy(l => l.Sequence).Select(l => new
            {
                l.Id, l.Sequence, l.TransactionDate, l.Description, l.Kind, l.Amount,
                l.InstallmentNumber, l.InstallmentCount, l.Coupon,
                Allocations = l.Allocations.Select(a => new
                {
                    a.Id, a.ExpenseId, a.PagoCuotaId, a.Amount,
                    ExpenseDescription = a.Expense?.UserId == userId ? a.Expense.Description : null,
                    ExpenseAmount = a.Expense != null ? (decimal?)a.Expense.Amount : null,
                    ExpenseHasInstallments = a.ExpenseId.HasValue && installmentExpenseIds.Contains(a.ExpenseId.Value),
                    QuotaNumber = a.PagoCuota != null ? a.PagoCuota.NroCuota : (int?)null,
                    QuotaAmount = a.PagoCuota != null ? (decimal?)a.PagoCuota.MontoCuota : null,
                    QuotaPaidAt = a.PagoCuota != null ? a.PagoCuota.PaidAt : null,
                    QuotaAccountingDate = a.PagoCuota != null ? a.PagoCuota.AccountingDate : null,
                    QuotaDescription = a.PagoCuota != null && a.Expense != null ? a.Expense.Description : null
                })
            })
        }));
    }

    [HttpGet("payments")]
    public async Task<IActionResult> GetPayments([FromQuery] int year, [FromQuery] int month)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        if (month is < 1 or > 12 || year is < 1900 or > 9999 || (year == 9999 && month == 12))
            return BadRequest("Indicá un período válido.");
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1);
        var payments = await db.CardStatementPayments
            .IgnoreQueryFilters()
            .AsTracking()
            .Where(p => p.CardStatement.UserId == userId && p.PaidAt >= start && p.PaidAt < end)
            .Include(p => p.CardStatement).ThenInclude(s => s.CreditCard)
            .Include(p => p.CardStatement).ThenInclude(s => s.Payments)
            .Include(p => p.CardStatement).ThenInclude(s => s.Lines).ThenInclude(l => l.Allocations).ThenInclude(a => a.Expense).ThenInclude(e => e!.Category)
            .AsSplitQuery()
            .OrderByDescending(p => p.PaidAt)
            .ToListAsync();
        return Ok(payments.Select(p =>
        {
            var statement = p.CardStatement;
            var purchases = statement.Lines.Where(l => l.Kind == "Purchase").ToList();
            // Only attribute an entire payment to purchases when the statement is
            // settled in one payment and its purchases explain the total exactly.
            // Partial payments and carried balances have no known category split.
            var canDistribute = statement.Payments.Count == 1 && statement.TotalDue == p.Amount
                && purchases.Sum(l => l.Amount) == p.Amount
                && !statement.Lines.Any(l => l.Kind == "Credit" && l.Amount != 0)
                && purchases.All(l => l.Allocations.All(a => a.Amount > 0) && l.Allocations.Sum(a => a.Amount) <= l.Amount);
            var breakdown = new List<PaymentCategoryAmount>();
            if (canDistribute)
            {
                foreach (var line in purchases)
                {
                    foreach (var allocation in line.Allocations)
                    {
                        var expense = allocation.Expense;
                        var category = expense?.UserId == userId ? expense.Category : null;
                        breakdown.Add(new(category?.Id, category?.Name ?? "Sin distribuir", allocation.Amount));
                    }
                    var remainder = line.Amount - line.Allocations.Sum(a => a.Amount);
                    if (remainder > 0) breakdown.Add(new(null, "Sin distribuir", remainder));
                }
            }
            else breakdown.Add(new(null, "Sin distribuir", p.Amount));
            return new
            {
                p.Id, p.CardStatementId, p.Amount, p.PaidAt, p.Note, statement.CreditCardId,
                CardName = statement.CreditCard.Name,
                statement.ClosingDate, statement.DueDate, statement.TotalDue,
                CategoryBreakdown = breakdown.GroupBy(b => new { b.CategoryId, b.CategoryName })
                    .Select(g => new PaymentCategoryAmount(g.Key.CategoryId, g.Key.CategoryName, g.Sum(b => b.Amount))),
                DistributionNote = canDistribute ? null : "Pago parcial, varios pagos o saldo con ajustes: distribución por categoría pendiente."
            };
        }));
    }

    private record PaymentCategoryAmount(int? CategoryId, string CategoryName, decimal Amount);

    [HttpPost("{statementId:int}/payments")]
    public async Task<IActionResult> AddPayment(int statementId, CardStatementPaymentInput input)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var statement = await db.CardStatements.FirstOrDefaultAsync(s => s.Id == statementId && s.UserId == userId);
        if (statement is null) return NotFound();
        if (input.Amount <= 0 || decimal.Round(input.Amount, 2) != input.Amount) return BadRequest("El importe debe ser mayor que cero y tener hasta dos decimales.");
        if (input.PaidAt.Date > DateTime.UtcNow.Date) return BadRequest("La fecha de pago no puede ser futura.");
        var paidSoFar = await db.CardStatementPayments.Where(p => p.CardStatementId == statementId).SumAsync(p => (decimal?)p.Amount) ?? 0m;
        if (statement.TotalDue.HasValue && paidSoFar + input.Amount > statement.TotalDue.Value)
            return BadRequest($"El pago supera el saldo pendiente del resumen ({Math.Max(0m, statement.TotalDue.Value - paidSoFar):N2}).");
        var payment = new CardStatementPayment
        {
            CardStatementId = statementId, Amount = input.Amount, PaidAt = input.PaidAt.Date,
            Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim()
        };
        db.CardStatementPayments.Add(payment);
        await db.SaveChangesAsync();
        return Ok(new { payment.Id, payment.CardStatementId, payment.Amount, payment.PaidAt, payment.Note });
    }

    [HttpDelete("{statementId:int}/payments/{paymentId:int}")]
    public async Task<IActionResult> DeletePayment(int statementId, int paymentId)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var payment = await db.CardStatementPayments.FirstOrDefaultAsync(p => p.Id == paymentId && p.CardStatementId == statementId && p.CardStatement.UserId == userId);
        if (payment is null) return NotFound();
        db.CardStatementPayments.Remove(payment);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("candidates")]
    public async Task<IActionResult> GetCandidates([FromQuery] int? allocationId)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        if (allocationId.HasValue && !await db.CardStatementLineAllocations.AnyAsync(a => a.Id == allocationId.Value && a.StatementLine.Statement.UserId == userId)) return NotFound();
        var expenses = await db.Expenses.Where(e => e.UserId == userId && !db.CardStatementLineAllocations.Any(a => a.ExpenseId == e.Id && a.PagoCuotaId == null && (!allocationId.HasValue || a.Id != allocationId.Value))).OrderByDescending(e => e.Date)
            .Select(e => new { e.Id, e.Description, e.Amount, e.Date, Category = e.Category.Name }).ToListAsync();
        var quotas = await db.PagosCuotas.Where(p => p.Expense != null && p.Expense.UserId == userId && !db.CardStatementLineAllocations.Any(a => a.PagoCuotaId == p.Id && (!allocationId.HasValue || a.Id != allocationId.Value)))
            .OrderByDescending(p => p.DueDate).Select(p => new
            {
                p.Id, p.ExpenseId, p.NroCuota, p.MontoCuota, p.DueDate,
                Description = p.Expense!.Description
            }).ToListAsync();
        return Ok(new { expenses, quotas });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateStatementInput input)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        if (!await db.CreditCards.AnyAsync(c => c.Id == input.CreditCardId && c.UserId == userId)) return BadRequest("La tarjeta seleccionada no existe.");
        var closing = input.ClosingDate.Date;
        if (input.DueDate.Date < closing) return BadRequest("El vencimiento no puede ser anterior al cierre.");
        if (input.Lines is null || input.Lines.Count == 0 || input.Lines.Count > 500) return BadRequest("Agregá entre 1 y 500 movimientos del resumen.");
        if (input.Lines.Any(l => string.IsNullOrWhiteSpace(l.Description) || l.Amount <= 0 || decimal.Round(l.Amount, 2) != l.Amount)) return BadRequest("Cada movimiento necesita descripción e importe válido.");
        if (await db.CardStatements.AnyAsync(s => s.UserId == userId && s.CreditCardId == input.CreditCardId && s.ClosingDate == closing)) return Conflict("Ya existe un resumen para esa tarjeta y fecha de cierre.");

        var statement = new CardStatement
        {
            UserId = userId, CreditCardId = input.CreditCardId, ClosingDate = closing,
            DueDate = input.DueDate.Date, PreviousBalance = input.PreviousBalance,
            TotalDue = input.TotalDue, SourceFileName = input.SourceFileName?.Trim()
        };
        var fingerprints = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < input.Lines.Count; index++)
        {
            var line = input.Lines[index];
            var description = line.Description.Trim();
            var fingerprint = Fingerprint(line.TransactionDate.Date, description, line.Kind, line.Amount, line.InstallmentNumber, line.InstallmentCount, line.Coupon);
            if (!fingerprints.Add(fingerprint)) return Conflict("El resumen contiene movimientos duplicados. Revisá las filas antes de guardar.");
            statement.Lines.Add(new CardStatementLine
            {
                Sequence = line.Sequence > 0 ? line.Sequence : index + 1,
                TransactionDate = line.TransactionDate.Date, Description = description,
                Kind = line.Kind is "Payment" or "Credit" or "Purchase" ? line.Kind : "Purchase",
                Amount = line.Amount, InstallmentNumber = line.InstallmentNumber,
                InstallmentCount = line.InstallmentCount, Coupon = line.Coupon?.Trim(), Fingerprint = fingerprint
            });
        }
        statement.Fingerprint = Fingerprint(closing, input.CreditCardId.ToString(), string.Join('|', statement.Lines.Select(x => x.Fingerprint)));
        db.CardStatements.Add(statement);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = statement.Id }, new { statement.Id });
    }

    [HttpPut("lines/{lineId:int}/allocation")]
    public async Task<IActionResult> SetAllocation(int lineId, AllocationInput input)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var line = await db.CardStatementLines.Include(l => l.Statement).FirstOrDefaultAsync(l => l.Id == lineId && l.Statement.UserId == userId);
        if (line is null) return NotFound();
        if (line.Kind != "Purchase") return BadRequest("Pagos y créditos del resumen no se vinculan con gastos.");
        if (line.InstallmentNumber.HasValue && !input.PagoCuotaId.HasValue)
            return BadRequest($"El resumen indica la cuota {line.InstallmentNumber.Value}; vinculá la cuota correspondiente, no el gasto completo.");
        if (input.Amount <= 0 || decimal.Round(input.Amount, 2) != input.Amount || input.Amount > line.Amount) return BadRequest("El importe asignado debe ser válido y no superar el movimiento del resumen.");
        if ((input.ExpenseId.HasValue ? 1 : 0) + (input.PagoCuotaId.HasValue ? 1 : 0) != 1) return BadRequest("Elegí un gasto o una cuota para vincular.");

        Expense? expense;
        int? quotaId = null;
        if (input.PagoCuotaId is int requestedQuotaId)
        {
            var quota = await db.PagosCuotas.Include(p => p.Expense).FirstOrDefaultAsync(p => p.Id == requestedQuotaId && p.Expense!.UserId == userId);
            if (quota?.Expense is null) return BadRequest("La cuota seleccionada no existe.");
            if (line.InstallmentNumber.HasValue && quota.NroCuota != line.InstallmentNumber.Value)
                return BadRequest($"El resumen indica la cuota {line.InstallmentNumber.Value}; elegí esa misma cuota del gasto.");
            expense = quota.Expense; quotaId = quota.Id;
        }
        else
        {
            expense = await db.Expenses.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == input.ExpenseId && e.UserId == userId);
            if (expense is null) return BadRequest("El gasto seleccionado no existe.");
        }
        var duplicate = await db.CardStatementLineAllocations.AnyAsync(a => a.Id != input.AllocationId && (quotaId.HasValue ? a.PagoCuotaId == quotaId : a.ExpenseId == expense.Id && a.PagoCuotaId == null));
        if (duplicate) return Conflict("Ese gasto o cuota ya está vinculado a otro movimiento de resumen.");
        var allocation = input.AllocationId.HasValue
            ? await db.CardStatementLineAllocations.FirstOrDefaultAsync(a => a.Id == input.AllocationId && a.StatementLineId == lineId)
            : null;
        if (input.AllocationId.HasValue && allocation is null) return NotFound();
        var alreadyAllocated = await db.CardStatementLineAllocations
            .Where(a => a.StatementLineId == lineId && (!input.AllocationId.HasValue || a.Id != input.AllocationId.Value))
            .SumAsync(a => (decimal?)a.Amount) ?? 0m;
        if (alreadyAllocated + input.Amount > line.Amount)
            return BadRequest("Las vinculaciones superarían el importe de este movimiento.");
        allocation ??= new CardStatementLineAllocation { StatementLineId = lineId };
        allocation.ExpenseId = expense.Id; allocation.PagoCuotaId = quotaId; allocation.Amount = input.Amount;
        if (allocation.Id == 0) db.CardStatementLineAllocations.Add(allocation);
        await db.SaveChangesAsync();
        return Ok(new { allocation.Id, allocation.ExpenseId, allocation.PagoCuotaId, allocation.Amount });
    }

    [HttpDelete("allocations/{allocationId:int}")]
    public async Task<IActionResult> DeleteAllocation(int allocationId)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var allocation = await db.CardStatementLineAllocations
            .Include(a => a.StatementLine).ThenInclude(l => l.Statement)
            .FirstOrDefaultAsync(a => a.Id == allocationId && a.StatementLine.Statement.UserId == userId);
        if (allocation is null) return NotFound();
        db.CardStatementLineAllocations.Remove(allocation);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("expenses/{expenseId:int}/shares")]
    public async Task<IActionResult> SetShares(int expenseId, SharesInput input)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var expense = await db.Expenses.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == expenseId && e.UserId == userId);
        if (expense is null) return NotFound();
        if (input.Shares is null || input.Shares.Count > 20 || input.Shares.Any(s => string.IsNullOrWhiteSpace(s.ParticipantName) || s.Amount <= 0 || decimal.Round(s.Amount, 2) != s.Amount)) return BadRequest("Revisá los integrantes y los importes de las partes.");
        if (input.Shares.Select(s => s.ParticipantName.Trim().ToLowerInvariant()).Distinct().Count() != input.Shares.Count) return BadRequest("Cada integrante debe aparecer una sola vez.");
        if (input.Shares.Sum(s => s.Amount) >= expense.Amount) return BadRequest("Las partes de otras personas deben sumar menos que el total; el resto es tu parte.");
        var receivedByParticipant = await db.ExpenseReimbursements
            .Where(r => r.UserId == userId && r.ExpenseId == expenseId)
            .GroupBy(r => r.ParticipantName)
            .Select(g => new { ParticipantName = g.Key, Total = g.Sum(r => r.Amount) })
            .ToDictionaryAsync(x => x.ParticipantName, x => x.Total);
        foreach (var received in receivedByParticipant)
        {
            var updatedShare = input.Shares.FirstOrDefault(s => string.Equals(s.ParticipantName.Trim(), received.Key, StringComparison.OrdinalIgnoreCase));
            if (updatedShare is null || updatedShare.Amount < received.Value)
                return BadRequest($"No se puede reducir la parte de {received.Key} por debajo de los reintegros ya registrados ({received.Value:N2}).");
        }
        var shares = await db.ExpenseShares.Where(s => s.UserId == userId && s.ExpenseId == expenseId).ToListAsync();
        db.ExpenseShares.RemoveRange(shares);
        db.ExpenseShares.AddRange(input.Shares.Select(s =>
        {
            var name = s.ParticipantName.Trim();
            var existingName = receivedByParticipant.Keys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
            return new ExpenseShare { UserId = userId, ExpenseId = expenseId, ParticipantName = existingName ?? name, AgreedAmount = s.Amount };
        }));
        await db.SaveChangesAsync();
        return Ok(new { expenseId, grossAmount = expense.Amount, ownerAmount = expense.Amount - input.Shares.Sum(s => s.Amount), shares = input.Shares });
    }

    [HttpPost("expenses/{expenseId:int}/reimbursements")]
    public async Task<IActionResult> AddReimbursement(int expenseId, ReimbursementInput input)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        var expense = await db.Expenses.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == expenseId && e.UserId == userId);
        if (expense is null) return NotFound();
        if (input.Amount <= 0 || decimal.Round(input.Amount, 2) != input.Amount || string.IsNullOrWhiteSpace(input.ParticipantName)) return BadRequest("Completá integrante e importe válido.");
        if (input.HistoricalUndated == input.ReceivedAt.HasValue) return BadRequest("Indicá la fecha del reintegro o marcá que es un reintegro histórico sin fecha conocida.");
        var share = await db.ExpenseShares.FirstOrDefaultAsync(s => s.UserId == userId && s.ExpenseId == expenseId && s.ParticipantName == input.ParticipantName.Trim());
        if (share is null) return BadRequest("Ese integrante no tiene una parte configurada para este gasto.");
        var alreadyReceived = await db.ExpenseReimbursements.Where(r => r.UserId == userId && r.ExpenseId == expenseId && r.ParticipantName == share.ParticipantName).SumAsync(r => (decimal?)r.Amount) ?? 0m;
        if (alreadyReceived + input.Amount > share.AgreedAmount) return BadRequest("El reintegro supera el importe pendiente de esa persona.");
        var reimbursement = new ExpenseReimbursement
        {
            UserId = userId, ExpenseId = expenseId, ParticipantName = share.ParticipantName,
            Amount = input.Amount, ReceivedAt = input.HistoricalUndated ? null : input.ReceivedAt!.Value.Date,
            HistoricalUndated = input.HistoricalUndated, Note = input.Note?.Trim()
        };
        db.ExpenseReimbursements.Add(reimbursement);
        await db.SaveChangesAsync();
        return Ok(new { reimbursement.Id, reimbursement.ExpenseId, reimbursement.ParticipantName, reimbursement.Amount, reimbursement.ReceivedAt, reimbursement.HistoricalUndated, reimbursement.Note });
    }

    [HttpGet("expenses/{expenseId:int}/shares")]
    public async Task<IActionResult> GetExpenseShares(int expenseId)
    {
        if (CurrentUserId is not int userId) return Unauthorized();
        if (!await db.Expenses.IgnoreQueryFilters().AnyAsync(e => e.Id == expenseId && e.UserId == userId)) return NotFound();
        var shares = await db.ExpenseShares.Where(s => s.UserId == userId && s.ExpenseId == expenseId).ToListAsync();
        var reimbursements = await db.ExpenseReimbursements.Where(r => r.UserId == userId && r.ExpenseId == expenseId).OrderBy(r => r.ReceivedAt).ToListAsync();
        return Ok(new { shares, reimbursements });
    }

    private static string Fingerprint(params object?[] parts) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", parts.Select(p => p switch
    {
        null => "",
        DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        decimal amount => amount.ToString("0.00", CultureInfo.InvariantCulture),
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        _ => p.ToString() ?? ""
    })))));

    public record StatementLineInput(int Sequence, DateTime TransactionDate, string Description, string Kind, decimal Amount, int? InstallmentNumber, int? InstallmentCount, string? Coupon);
    public record CreateStatementInput(int CreditCardId, DateTime ClosingDate, DateTime DueDate, decimal? PreviousBalance, decimal? TotalDue, string? SourceFileName, List<StatementLineInput> Lines);
    public record CardStatementPaymentInput(DateTime PaidAt, decimal Amount, string? Note);
    public record AllocationInput(decimal Amount, int? ExpenseId, int? PagoCuotaId, int? AllocationId = null);
    public record SharesInput(List<ShareInput> Shares);
    public record ShareInput(string ParticipantName, decimal Amount);
    public record ReimbursementInput(string ParticipantName, decimal Amount, DateTime? ReceivedAt, bool HistoricalUndated, string? Note);
}
