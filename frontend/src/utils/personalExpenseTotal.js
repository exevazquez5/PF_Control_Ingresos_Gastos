import { filterByMonth } from './transactionTotals';

const toCents = (amount) => Math.round(amount * 100);
const normalizeName = (name) => (name || '').trim().toLowerCase();

export function calculatePersonalExpenseTotal(totalOutflows, outflows, payments, bills, statements, month) {
  const directExpenses = outflows.filter((expense) => expense.type !== 'cuota' && !expense.isDeleted && expense.amount > 0);
  const directAmounts = new Map(directExpenses.map((expense) => [expense.id, toCents(expense.amount)]));
  const linkedExpenseIds = new Set(bills.map((bill) => bill.expenseId));
  const monthPayments = filterByMonth(payments.map((payment) => ({ ...payment, date: payment.paidAt })), month);
  const distributableStatements = new Set(monthPayments
    .filter((payment) => !payment.distributionNote)
    .map((payment) => payment.cardStatementId));

  const statementAmounts = new Map();
  for (const statement of statements) {
    if (!statement.payments?.length) continue;
    for (const line of statement.lines) {
      if (line.kind !== 'Purchase') continue;
      for (const allocation of line.allocations) {
        if (allocation.expenseId == null || allocation.pagoCuotaId != null) continue;
        // A card reimbursement belongs with the statement payment, even if
        // the raw expense is also listed in the purchase month.
        directAmounts.delete(allocation.expenseId);
        if (distributableStatements.has(statement.id)) {
          const amount = statementAmounts.get(allocation.expenseId) || 0;
          statementAmounts.set(allocation.expenseId, amount + toCents(allocation.amount));
        }
      }
    }
  }

  const paidBills = bills.filter((bill) => bill.paidAt && !bill.ownerShareWasHistoricalAmount);
  const groupedBills = filterByMonth(paidBills.filter((bill) => bill.expenseId == null)
    .map((bill) => ({ ...bill, date: bill.paidAt })), month);
  const groupedBillIds = new Set(groupedBills.map((bill) => bill.id));
  let reimbursementCents = 0;
  const countedExpenses = new Set();

  for (const bill of paidBills) {
    let coveredCents;
    if (bill.expenseId != null) {
      const id = bill.expenseId;
      if (countedExpenses.has(id)) continue;
      coveredCents = statementAmounts.get(id) ?? directAmounts.get(id) ?? 0;
      countedExpenses.add(id);
    } else {
      // Existing grouped bills (such as AySA) have multiple cash movements
      // and no single expense link. Only accept an unambiguous exact match.
      if (!groupedBillIds.has(bill.id)) continue;
      const provider = normalizeName(bill.providerSnapshot);
      if (!provider || groupedBills.filter((item) => normalizeName(item.providerSnapshot) === provider).length !== 1) continue;
      const candidates = directExpenses.filter((expense) => !linkedExpenseIds.has(expense.id)
        && directAmounts.has(expense.id) && normalizeName(expense.description) === provider);
      const paidDay = bill.paidAt.slice(0, 10);
      if (candidates.length < 2 || !candidates.some((expense) => expense.date.slice(0, 10) === paidDay)
        || candidates.some((expense) => expense.date.slice(0, 10) > paidDay)) continue;
      coveredCents = candidates.reduce((total, expense) => total + directAmounts.get(expense.id), 0);
      if (coveredCents !== toCents(bill.grossAmount)) continue;
    }

    const receivedCents = bill.reimbursements.reduce((total, receipt) => total + toCents(receipt.amount), 0);
    reimbursementCents += Math.min(Math.max(0, receivedCents), coveredCents, toCents(bill.grossAmount));
  }

  return {
    amount: (toCents(totalOutflows) - reimbursementCents) / 100,
    reimbursements: reimbursementCents / 100,
  };
}
