// Shared combo helpers (A-21 screen and the contract form).

// Price of a combo = per table × tables + fixed part (current default prices of the services).
export const comboFormula = (items) => items.reduce((acc, i) => (i.perTable
  ? { ...acc, perTable: acc.perTable + i.quantity * i.unitPrice }
  : { ...acc, fixed: acc.fixed + i.quantity * i.unitPrice }), { perTable: 0, fixed: 0 });

export const comboEstimate = (items, tables) => {
  const { perTable, fixed } = comboFormula(items);
  return perTable * tables + fixed;
};

// The combo suggested for a hall: the largest "from guests" the hall reaches, lowest order on a tie (PackagePolicy.Suggest).
export const suggestedFor = (combos, hallMaxCapacity) => combos
  .filter((c) => c.active && c.items.length > 0 && c.suggestedFromGuests <= hallMaxCapacity)
  .sort((a, b) => b.suggestedFromGuests - a.suggestedFromGuests || a.sortOrder - b.sortOrder)[0]?.packageId ?? null;
