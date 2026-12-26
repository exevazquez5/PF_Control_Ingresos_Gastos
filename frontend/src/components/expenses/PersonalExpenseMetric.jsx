import formatCurrency from '../../utils/format';

export default function PersonalExpenseMetric({ summary }) {
  return (
    <>
      <p className="font-medium text-indigo-800 dark:text-indigo-200">Costo personal del mes</p>
      {summary.loading ? (
        <p role="status" className="mt-1 text-sm text-gray-600 dark:text-gray-300">Calculando…</p>
      ) : summary.error ? (
        <p className="mt-1 text-sm text-gray-600 dark:text-gray-300">No se pudo calcular el costo personal.</p>
      ) : (
        <>
          <p className="mt-1 text-2xl font-bold text-indigo-900 dark:text-indigo-100">
            {formatCurrency(summary.amount)}
          </p>
          <p className="mt-2 text-xs text-gray-600 dark:text-gray-300">
            Reintegros de servicios descontados: {formatCurrency(summary.reimbursements)}
          </p>
        </>
      )}
    </>
  );
}
