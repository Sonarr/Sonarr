"""Wspólne reguły mapy projektu: co jest szumem, jak ścieżka przechodzi w obszar (moduł).

Używają go hotspots.py (commity) i fixes.py (pliki z PR-ów), żeby oba źródła liczyły obszary tak samo.
Skrypty uruchamiane z `python -I` dodają swój folder do sys.path, żeby móc zaimportować ten moduł.
"""
import os
import re

NOISE_RULES = [
    ("lockfile", re.compile(r"(^|/)(yarn\.lock|package-lock\.json|pnpm-lock\.yaml|packages\.lock\.json|[^/]*\.lock)$", re.I)),
    ("snapshot", re.compile(r"(\.snap$|__snapshots__/)", re.I)),
    ("generated", re.compile(r"(\.css\.d\.ts$|openapi\.json$|swagger\.json$|\.designer\.cs$|\.min\.(js|css)$|/generated/)", re.I)),
    ("translations", re.compile(r"/Localization/Core/[^/]+\.json$", re.I)),
    ("dotenv", re.compile(r"(^|/)\.env", re.I)),
    ("graphics/fonts", re.compile(r"\.(png|jpe?g|gif|svg|ico|webp|bmp|ttf|woff2?|eot|otf)$", re.I)),
    ("ci/devtools", re.compile(r"^(\.github|\.devcontainer|\.vscode|\.idea|distribution|docker|\.husky|scripts)/", re.I)),
    ("config", re.compile(
        r"(\.(csproj|props|targets|sln|slnx|ruleset|ya?ml|config|editorconfig|gitignore|gitattributes|npmrc|nvmrc|browserslistrc)$"
        r"|(^|/)(package\.json|tsconfig[^/]*\.json|global\.json|stylecop\.json|nuget\.config|dotnet-tools\.json|renovate\.json)$"
        r"|(^|/)\.(eslintrc|stylelintrc|prettierrc|babelrc)[^/]*$"
        r"|(^|/)[^/]*\.config\.(js|cjs|mjs|ts)$"
        r"|(^|/)(azure-pipelines[^/]*|build\.sh|test\.sh|Dockerfile[^/]*)$)", re.I)),
    ("docs", re.compile(r"(\.md$|(^|/)LICENSE[^/]*$)", re.I)),
    ("test-fixtures", re.compile(r"\.Test/Files/", re.I)),
]

# Foldery tworzące jedną warstwę wygaszaną w jednej migracji -> jeden obszar w rankingach.
MERGE_GROUPS = {
    "frontend/src/Store + frontend/src/App/State (Redux)": ["frontend/src/Store", "frontend/src/App/State"],
}


def noise_kind(path):
    for kind, rx in NOISE_RULES:
        if rx.search(path):
            return kind
    return None


def stem(p):
    """(folder, rdzeń nazwy, rodzina rozszerzeń) - Foo.js/Foo.tsx i Foo.css/Foo.module.css mają ten sam klucz."""
    d, b = os.path.split(p)
    b = re.sub(r"\.module(?=\.)", "", b)
    b = re.sub(r"\.(js|jsx|ts|tsx|css)$", "", b)
    ext = os.path.splitext(p)[1]
    return d, b, "js" if ext in (".js", ".jsx", ".ts", ".tsx") else ext


def head_dirs_of(files):
    dirs = set()
    for f in files:
        parts = f.split("/")
        for i in range(1, len(parts)):
            dirs.add("/".join(parts[:i]))
    return dirs


def prod_of_test(p, head_dirs):
    """src/X.Test/FooTests/... -> src/X/Foo/... (testy doliczane do modułu, który testują)."""
    parts = p.split("/")
    if parts[0] != "src" or len(parts) < 3 or not parts[1].endswith(".Test") or "Integration" in parts[1]:
        return p, False
    proj = parts[1][:-5]
    d = parts[2]
    base = d[:-5] if d.endswith("Tests") else d
    for cand in (base, base + "s", base.rstrip("s"), base + "es"):
        if f"src/{proj}/{cand}" in head_dirs:
            return "/".join(["src", proj, cand] + parts[3:]), True
    return "/".join(["src", proj, base] + parts[3:]), True


def feature_key(p, head_dirs, fe_depth=4, be_depth=3):
    """Frontend: 2 poziomy pod frontend/src; backend: 1 poziom pod projektem; testy -> moduł produkcyjny."""
    p2, _ = prod_of_test(p, head_dirs)
    parts = p2.split("/")
    depth = fe_depth if parts[0] == "frontend" else be_depth if parts[0] == "src" else 2
    return "/".join(parts[:min(depth, len(parts) - 1)]) or "(root)"


def area_key(p, head_dirs):
    """Obszar używany w raportach: feature_key + połączenie folderów z MERGE_GROUPS."""
    for label, prefixes in MERGE_GROUPS.items():
        if any(p == pre or p.startswith(pre + "/") for pre in prefixes):
            return label
    return feature_key(p, head_dirs)


def resolve(p, rename):
    """Przepina starą ścieżkę na obecną według mapy zmian nazw (łańcuchy a -> b -> c)."""
    seen = set()
    while p in rename and p not in seen:
        seen.add(p)
        p = rename[p]
    return p
