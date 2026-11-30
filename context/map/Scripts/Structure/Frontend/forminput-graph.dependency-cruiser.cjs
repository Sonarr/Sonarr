/*
 * Config dependency-cruisera do grafu T5 (FormInput jako rejestr kontrolek) z
 * WideScan/Structure/Frontend/ryzyka-testowalnosci.md.
 *
 * Bierze `options` z `.dependency-cruiser.cjs` bez jego reguł, tak jak config grafu T4. Zakres ustawia `--include-only`
 * w komendzie: regex wypisuje `forminput-graph.cjs scope`.
 *
 * Motyw (wcześniejsze kryterium wygrywa):
 * - stara ścieżka HTTP (jQuery): `requestAction.js`, `createAjaxRequest.js`, pomarańczowe;
 * - klient fetch: `useApiQuery.ts`, `useApiMutation.ts`, `fetchJson.ts`, niebieskie;
 * - FormInput.tsx (componentMap importuje każdą kontrolkę): jasnoczerwony, jak w grafie T4;
 * - pozostałe białe; role (punkt mockowania, endpoint) dopisuje forminput-graph.cjs;
 * - importy samych typów: przerywane i szare, bo znikają z JS.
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
          graph: { rankdir: 'LR', ranksep: '0.5', nodesep: '0.22', fontsize: '10', splines: 'true' },
          node: { fontsize: '10', fillcolor: '#ffffff' },
          edge: { color: '#868e96', penwidth: '1.3', arrowsize: '0.7' },
          modules: [
            { criteria: { source: '/Utilities/(requestAction|createAjaxRequest)[.]js$' }, attributes: { fillcolor: '#ffc078', color: '#e8590c', penwidth: '2.5' } },
            { criteria: { source: '/(Helpers/Hooks/useApi(Query|Mutation)|Utilities/Fetch/fetchJson)[.]ts$' }, attributes: { fillcolor: '#a5d8ff', color: '#1971c2', penwidth: '2.5' } },
            { criteria: { source: '/Components/Form/FormInput[.]tsx$' }, attributes: { fillcolor: '#ffc9c9', color: '#c92a2a', penwidth: '2.5' } },
            { criteria: { source: '[.](tsx?|jsx?)$' }, attributes: { fillcolor: '#ffffff' } },
          ],
          dependencies: [
            {
              criteria: { dependencyTypes: ['type-only', 'pre-compilation-only'] },
              attributes: { style: 'dashed', color: '#adb5bd', penwidth: '1.0', arrowhead: 'onormal' },
            },
          ],
        },
      },
    },
  },
};
