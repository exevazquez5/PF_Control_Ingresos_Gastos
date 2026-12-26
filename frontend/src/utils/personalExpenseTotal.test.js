import { describe, expect, it } from 'vitest';
import { calculatePersonalExpenseTotal } from './personalExpenseTotal';

const december = new Date(2026, 11, 1);

describe('calculatePersonalExpenseTotal', () => {
  it('uses confirmed reimbursements, including undated ones, for the included outflows', () => {
    const outflows = [{ id: 1, amount: 159426.09 }, { id: 2, amount: 38000 }];
    const bills = [
      { id: 10, expenseId: 1, paidAt: '2026-12-03', period: '2026-11-01', grossAmount: 159426.09,
        reimbursements: [{ date: null, amount: 26571.01 }, { date: '2027-01-03', amount: 53142.03 }],
        shares: [{ agreedAmount: 132855.07 }] },
      { id: 11, expenseId: 2, paidAt: '2026-12-05', grossAmount: 228000, ownerShareWasHistoricalAmount: true,
        reimbursements: [{ date: null, amount: 190000 }] },
      { id: 12, expenseId: 3, paidAt: '2026-11-08', grossAmount: 3500, reimbursements: [{ amount: 1000 }] },
    ];
    expect(calculatePersonalExpenseTotal(197426.09, outflows, [], bills, [], december))
      .toEqual({ amount: 117713.05, reimbursements: 79713.04 });
  });

  it('includes the two AySA movements only when they exactly match the grouped paid bill', () => {
    const aySA = [
      { id: 1, description: 'AySA', date: '2026-12-03T14:53:00', amount: 40388.63 },
      { id: 2, description: 'AySA', date: '2026-12-23T18:17:00', amount: 15702.12 },
    ];
    const bill = { id: 10, expenseId: null, providerSnapshot: 'AySA', paidAt: '2026-12-23',
      grossAmount: 56090.75, reimbursements: [{ date: null, amount: 44872.60 }] };
    expect(calculatePersonalExpenseTotal(56090.75, aySA, [], [bill], [], december))
      .toEqual({ amount: 11218.15, reimbursements: 44872.60 });
    expect(calculatePersonalExpenseTotal(40388.63, aySA.slice(0, 1), [], [bill], [], december))
      .toEqual({ amount: 40388.63, reimbursements: 0 });
  });

  it('applies card service reimbursements to the paid statement once', () => {
    const bills = [{ id: 10, expenseId: 1, paidAt: '2026-11-26', grossAmount: 100,
      reimbursements: [{ date: null, amount: 25 }] }];
    const statements = [{ id: 11, payments: [{ paidAt: '2026-12-09' }],
      lines: [{ kind: 'Purchase', allocations: [{ expenseId: 1, amount: 100 }] }] }];
    const payment = { cardStatementId: 11, paidAt: '2026-12-09' };
    expect(calculatePersonalExpenseTotal(500, [], [payment], bills, statements, december))
      .toEqual({ amount: 475, reimbursements: 25 });
    expect(calculatePersonalExpenseTotal(100, [{ id: 1, amount: 100 }], [payment], bills, statements, new Date(2026, 10, 1)))
      .toEqual({ amount: 100, reimbursements: 0 });
    expect(calculatePersonalExpenseTotal(50, [], [{ ...payment, distributionNote: 'Pago parcial' }], bills, statements, december))
      .toEqual({ amount: 50, reimbursements: 0 });
  });
});
