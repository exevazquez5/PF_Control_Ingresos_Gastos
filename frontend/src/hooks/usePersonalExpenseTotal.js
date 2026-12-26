import { useEffect, useState } from 'react';
import api from '../api/axios.config';
import { calculatePersonalExpenseTotal } from '../utils/personalExpenseTotal';

export function usePersonalExpenseTotal(totalOutflows, outflows, payments, month, enabled) {
  const monthKey = month.getTime();
  const [sources, setSources] = useState(null);

  useEffect(() => {
    if (!enabled) return;

    let active = true;
    Promise.all([
      api.get('/expense-workspace/bills'),
      api.get('/card-statements'),
    ]).then(([bills, statements]) => {
      if (active) setSources({ monthKey, bills: bills.data, statements: statements.data });
    }).catch(() => {
      if (active) setSources({ monthKey, error: true });
    });

    return () => { active = false; };
  }, [enabled, monthKey]);

  if (!enabled || sources?.monthKey !== monthKey) return { loading: true };
  if (sources.error) return { error: true };

  return calculatePersonalExpenseTotal(totalOutflows, outflows, payments, sources.bills, sources.statements, month);
}
