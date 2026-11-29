/*
 * Config dependency-cruisera do grafu T4 (TDZ w componentMap) z WideScan/Structure/Frontend/ryzyka-testowalnosci.md.
 *
 * Bierze `options` z `.dependency-cruiser.cjs` (aliasy, rozszerzenia, tsPreCompilationDeps: 'specify', exclude CSS),
 * ale bez jego reguł: etykiety `no-circular-*` i `SDP` mylą przy tym pytaniu (np. runtime PathInput → PathInputInternal
 * jest tam zgłoszony jako `no-circular-type-only`). Zakres ustawia `--include-only` w komendzie, a nie ten plik.
 *
 * Motyw (kolejność ma znaczenie: wcześniejsze kryterium wygrywa z późniejszym i z motywem domyślnym):
 * - moduły z `--highlight` (pliki czytane przy ładowaniu przez componentMap): czerwone, pogrubione;
 * - FormInput.tsx (buduje componentMap na poziomie modułu): jasnoczerwony, pogrubiony;
 * - pozostałe: białe, role (wejście testu, ścieżka aplikacji, splot) dopisuje tdz-graph.cjs;
 * - importy samych typów (`type-only`, `pre-compilation-only`): przerywane i szare, bo znikają z JS.
 */
const base = require('../../../../../.dependency-cruiser.cjs');

module.exports = {
  forbidden: [],
  options: {
    ...base.options,
    reporterOptions: {
      ...base.options.reporterOptions,
      dot: {
        ...base.options.reporterOptions.dot,
        theme: {
          graph: { rankdir: 'LR', ranksep: '0.45', nodesep: '0.3', fontsize: '10', splines: 'true' },
          node: { fontsize: '10', fillcolor: '#ffffff' },
          edge: { color: '#868e96', penwidth: '1.4', arrowsize: '0.7' },
          modules: [
            { criteria: { matchesHighlight: true }, attributes: { fillcolor: '#ff8787', color: '#c92a2a', penwidth: '2.5' } },
            { criteria: { source: '/Components/Form/FormInput[.]tsx$' }, attributes: { fillcolor: '#ffc9c9', color: '#c92a2a', penwidth: '2.5' } },
            { criteria: { source: '[.]tsx?$' }, attributes: { fillcolor: '#ffffff' } },
          ],
          dependencies: [
            {
              criteria: { dependencyTypes: ['type-only', 'pre-compilation-only'] },
              attributes: { style: 'dashed', color: '#adb5bd', penwidth: '1.0', arrowhead: 'onormal' },
            },
            { criteria: { circular: true }, attributes: { arrowhead: 'normal' } },
          ],
        },
      },
    },
  },
};
