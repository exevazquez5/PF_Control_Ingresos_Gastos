namespace ExpensesTracker.api.Models;

public class SharedService
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public int DueDay { get; set; } = 10;
    public bool IsArchived { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<SharedServiceParticipant> Participants { get; set; } = new List<SharedServiceParticipant>();
}

public class SharedServiceParticipant
{
    public int Id { get; set; }
    public int ServiceId { get; set; }
    public SharedService Service { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public decimal SharePercent { get; set; }
    public bool IsOwner { get; set; }
}

public class SharedServiceBill
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ServiceId { get; set; }
    public SharedService Service { get; set; } = null!;
    public DateTime Period { get; set; }
    public string ServiceNameSnapshot { get; set; } = string.Empty;
    public string ProviderSnapshot { get; set; } = string.Empty;
    public decimal GrossAmount { get; set; }
    public DateTime DueDate { get; set; }
    public DateTime? PaidAt { get; set; }
    public int? ExpenseId { get; set; }
    public bool OwnerShareWasHistoricalAmount { get; set; }
    public Expense? Expense { get; set; }
    public ICollection<SharedServiceBillShare> Shares { get; set; } = new List<SharedServiceBillShare>();
    public ICollection<SharedServiceReimbursement> Reimbursements { get; set; } = new List<SharedServiceReimbursement>();
}

public class SharedServiceBillShare
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public SharedServiceBill Bill { get; set; } = null!;
    public string ParticipantNameSnapshot { get; set; } = string.Empty;
    public decimal AgreedAmount { get; set; }
}

public class SharedServiceReimbursement
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int BillId { get; set; }
    public SharedServiceBill Bill { get; set; } = null!;
    public string ParticipantName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime? Date { get; set; }
    public string? Note { get; set; }
}

public class TaxObligation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = "Monotributo";
    public string Description { get; set; } = string.Empty;
    public DateTime Period { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Amount { get; set; }
    public DateTime? PaidAt { get; set; }
    public int? ExpenseId { get; set; }
    public Expense? Expense { get; set; }
}

/// <summary>A monthly card statement snapshot. The payment of the statement is not an expense.</summary>
public class CardStatement
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CreditCardId { get; set; }
    public CreditCard CreditCard { get; set; } = null!;
    public DateTime ClosingDate { get; set; }
    public DateTime DueDate { get; set; }
    public decimal? PreviousBalance { get; set; }
    public decimal? TotalDue { get; set; }
    public string? SourceFileName { get; set; }
    public string? Fingerprint { get; set; }
    public ICollection<CardStatementLine> Lines { get; set; } = new List<CardStatementLine>();
    public ICollection<CardStatementPayment> Payments { get; set; } = new List<CardStatementPayment>();
}

/// <summary>A real cash payment made toward a credit card statement.</summary>
public class CardStatementPayment
{
    public int Id { get; set; }
    public int CardStatementId { get; set; }
    public CardStatement CardStatement { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public string? Note { get; set; }
}

public class CardStatementLine
{
    public int Id { get; set; }
    public int StatementId { get; set; }
    public CardStatement Statement { get; set; } = null!;
    public int Sequence { get; set; }
    public DateTime TransactionDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Kind { get; set; } = "Purchase";
    /// <summary>Positive absolute amount. Kind determines whether it increases or reduces the balance.</summary>
    public decimal Amount { get; set; }
    public int? InstallmentNumber { get; set; }
    public int? InstallmentCount { get; set; }
    public string? Coupon { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
    public ICollection<CardStatementLineAllocation> Allocations { get; set; } = new List<CardStatementLineAllocation>();
}

/// <summary>Links a printed statement line to one or more canonical expenses/installments.</summary>
public class CardStatementLineAllocation
{
    public int Id { get; set; }
    public int StatementLineId { get; set; }
    public CardStatementLine StatementLine { get; set; } = null!;
    public int? ExpenseId { get; set; }
    public Expense? Expense { get; set; }
    public int? PagoCuotaId { get; set; }
    public PagoCuota? PagoCuota { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>Snapshot of the portion of a card purchase owed by another household member.</summary>
public class ExpenseShare
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ExpenseId { get; set; }
    public Expense Expense { get; set; } = null!;
    public string ParticipantName { get; set; } = string.Empty;
    public decimal AgreedAmount { get; set; }
}

public class ExpenseReimbursement
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ExpenseId { get; set; }
    public Expense Expense { get; set; } = null!;
    public string ParticipantName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    /// <summary>Null only for a pre-existing reimbursement whose receipt date is unknown.</summary>
    public DateTime? ReceivedAt { get; set; }
    public bool HistoricalUndated { get; set; }
    public string? Note { get; set; }
}
