'use strict';
/*
 * Definicje warstw frontendu Sonarr: jedno źródło dla reguł (layers.dependency-cruiser.cjs) i raportu (layers-report.cjs).
 *
 * Warstwy wyznaczono z macierzy importów folderów najwyższego poziomu (layers-matrix.cjs). Projekt sam ich nie dokumentuje.
 * Od dołu:
 *  BAZA      typings, Utilities, Styles, Shared, Helpers/Props
 *  INFRA     Helpers/Hooks + pliki w Helpers/, stan aplikacji w App (appStore, queryClient, messagesStore,
 *            useTranslations, ModelBase, Select/, State/)
 *  DOMENA    małe moduły danych bez UI: Quality, Language, Tags, Filters, Commands, Path, DownloadClient, Season,
 *            Internationalization, OAuth
 *  KIT       Components/ bez szkieletu
 *  FUNKCJE   ekrany (FEAT). Pliki danych to FUNKCJE_DANE (.ts/.js i hooki use*.tsx), pliki UI to FUNKCJE_UI (pozostałe .tsx/.jsx)
 *  SZKIELET  index.ts, bootstrap.tsx, App/App*.tsx i modale aplikacji, Components/Page/{Page,ErrorPage,LoadingPage}.tsx,
 *            Components/Page/{Header,Sidebar}/, Components/Router/
 * Poza warstwami: Diag/ (konsola deweloperska ładowana przez bootstrap.tsx), polyfills.js.
 *
 * REJESTR to rejestry i konfiguracja zapisana jako kod. Duża liczba ich importów wynika z projektu, a nie z łamania granic.
 * Regexy nie mają zagnieżdżonych kwantyfikatorów, bo dependency-cruiser odrzuca je jako „unsafe regular expression”.
 */
const S = '^frontend/src/';
const FEAT = 'Series|Episode|EpisodeFile|Settings|Activity|AddSeries|Calendar|InteractiveImport|InteractiveSearch|System|Wanted|Statistics|Organize|Parse|FirstRun|RootFolder';
const HOOK_TSX = '/use[A-Z][^/]*[.]tsx$';

const LAYER = {
  BAZA: [`${S}(typings|Utilities|Styles|Shared|Helpers/Props)/`],
  INFRA: [`${S}Helpers/Hooks/`, `${S}Helpers/[^/]+$`, `${S}App/(appStore|queryClient|messagesStore|useTranslations|ModelBase)[.]ts$`, `${S}App/(Select|State)/`],
  DOMENA: [`${S}(Quality|Language|Tags|Filters|Commands|Path|DownloadClient|Season|Internationalization|OAuth)/`],
  KIT: [`${S}Components/`],
  FUNKCJE: [`${S}(${FEAT})/`],
  FUNKCJE_UI: [`${S}(${FEAT})/.*[.](tsx|jsx)$`],
  FUNKCJE_DANE: [`${S}(${FEAT})/.*[.](ts|js)$`, `${S}(${FEAT})/.*${HOOK_TSX}`],
  SZKIELET: [`${S}(index[.]ts|bootstrap[.]tsx)$`, `${S}App/(App|AppRoutes|AppUpdatedModal|AppUpdatedModalContent|ApplyTheme|ConnectionLostModal)[.]tsx$`,
    `${S}Components/Page/(Page|ErrorPage|LoadingPage)[.]tsx$`, `${S}Components/Page/(Header|Sidebar)/`, `${S}Components/Router/`],
};
const LAYER_NOT = { FUNKCJE_UI: [HOOK_TSX] };

const REJESTR = {
  BAZA: [`${S}Helpers/Props/`, `${S}Utilities/String/translate[.]ts$`],
  DOMENA: [`${S}Commands/CommandNames[.]ts$`],
  KIT: [`${S}Components/keyboardShortcuts[.]tsx$`, `${S}Components/Form/FormInput[.]tsx$`],
  SZKIELET: [`${S}App/AppRoutes[.]tsx$`, `${S}Components/Page/Sidebar/PageSidebar[.]tsx$`],
};
// Pliki rejestrów do zestawienia fan-in/fan-out w raporcie (Helpers/Props przez punkt wejścia index.js).
const REJESTR_PLIKI = ['Helpers/Props/index.js', 'Utilities/String/translate.ts', 'Commands/CommandNames.ts',
  'Components/keyboardShortcuts.tsx', 'Components/Form/FormInput.tsx', 'App/AppRoutes.tsx', 'Components/Page/Sidebar/PageSidebar.tsx'];

const rx = (list) => list.map((r) => new RegExp(r));
const is = (name, p) => rx(LAYER[name]).some((r) => r.test(p)) && !rx(LAYER_NOT[name] || []).some((r) => r.test(p));

/** Warstwa pliku (pełna ścieżka z depcruise). Kolejność ma znaczenie: szkielet leży w App/ i Components/. */
function layerOf(p) {
  if (p.startsWith('node_modules/')) return 'npm';
  if (!p.startsWith('frontend/src/')) return 'inne';
  for (const name of ['SZKIELET', 'BAZA', 'INFRA', 'DOMENA', 'KIT']) if (is(name, p)) return name;
  if (is('FUNKCJE_UI', p)) return 'FUNKCJE_UI';
  if (is('FUNKCJE_DANE', p)) return 'FUNKCJE_DANE';
  return 'inne';
}

module.exports = { S, FEAT, HOOK_TSX, LAYER, LAYER_NOT, REJESTR, REJESTR_PLIKI, layerOf };
