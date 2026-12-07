"""m4l4-3: weryfikacja twierdzen strukturalnych, na ktorych stoi ranking w research.md (refactor-opportunities).

Twierdzenia R0-R38 (lista z kotwicami w research.md, sekcja "Weryfikacja twierdzen (ast-grep)").
Uruchomienie z dowolnego katalogu: python -I verify.py [R1 R2 ...]  (bez argumentow: wszystkie)
Dla kazdej kontroli: regula ast-grep (YAML zapisany jako JSON), wynik (plik:linia),
niezalezny grep (regex tekstowy po liniach) i roznice miedzy nimi. Kazde zero z ast-grep ma kontrolny grep.

Wymaga ast-grep >= 0.51 i GNU grep. Sciezki mozna nadpisac zmiennymi AST_GREP i GREP.
Na Windows: GNU grep z Git for Windows (MSYS). Wzorzec idzie przez plik (-f), bo MSYS
globbuje argumenty z ?, *, [ uruchomione z procesu natywnego i zjada ukosniki wsteczne.
Binarke ast-grep wolamy wprost (nie przez shim .cmd), zeby cmd.exe nie dotykal argumentow.
Helpery sg/grep/show/compare przejete z context/changes/multi-season-packages-analysis/ast-grep/verify.py.
"""
import glob
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from collections import Counter, OrderedDict


def _find_ast_grep():
    if os.environ.get("AST_GREP"):
        return os.environ["AST_GREP"]
    npm_root = os.path.join(os.environ.get("APPDATA", ""), "npm", "node_modules", "@ast-grep", "cli")
    native = glob.glob(os.path.join(npm_root, "node_modules", "@ast-grep", "cli-*", "ast-grep*"))
    return native[0] if native else shutil.which("ast-grep")


def _find_grep():
    if os.environ.get("GREP"):
        return os.environ["GREP"]
    git_grep = "C:/Program Files/Git/usr/bin/grep.exe"
    return git_grep if os.path.exists(git_grep) else shutil.which("grep")


# context/changes/<change-id>/ast-grep/verify.py -> katalog glowny repo
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 4)).replace("\\", "/")
SG = _find_ast_grep()
GREP = _find_grep()
RULES = os.path.join(tempfile.gettempdir(), "m4l4-sgverify-rules")
os.makedirs(RULES, exist_ok=True)

SRC = "src"
CORE = "src/NzbDrone.Core"
CORE_TEST = "src/NzbDrone.Core.Test"
API3 = "src/Sonarr.Api.V3"
API5 = "src/Sonarr.Api.V5"
FE = "frontend/src"
SPEC_IMPORT = CORE + "/MediaFiles/EpisodeImport/Specifications"
SPEC_DL = CORE + "/DecisionEngine/Specifications"
MIGR = CORE + "/Datastore/Migration"

MSPS = SPEC_IMPORT + "/MultiSeasonPackSpecification.cs"
MSPS_FX = CORE_TEST + "/MediaFiles/EpisodeImport/Specifications/MultiSeasonPackSpecificationFixture.cs"
MSI_FX = CORE_TEST + "/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs"
CDS = CORE + "/Download/CompletedDownloadService.cs"
MIS = CORE + "/MediaFiles/EpisodeImport/Manual/ManualImportService.cs"
IDM = CORE + "/MediaFiles/EpisodeImport/ImportDecisionMaker.cs"
PARSER = CORE + "/Parser/Parser.cs"
PSVC = CORE + "/Parser/ParsingService.cs"
OPENAPI5 = API5 + "/openapi.json"


def norm(p):
    p = p.replace("\\", "/")
    if p.startswith(ROOT + "/"):
        p = p[len(ROOT) + 1:]
    if p.startswith("./"):
        p = p[2:]
    return p


def is_test(p):
    parts = norm(p).split("/")
    return len(parts) > 1 and parts[0] == "src" and "Test" in parts[1]


def keep(p, scope):
    if scope == "nontest":
        return not is_test(p)
    if scope == "test":
        return is_test(p)
    return True


def sg(rule, paths, lang="csharp", scope="all", name="r", extra=None):
    doc = {"id": name, "language": lang, "severity": "info", "rule": rule}
    if extra:
        doc.update(extra)
    rf = os.path.join(RULES, name + ".yml")
    with open(rf, "w", encoding="utf-8") as f:
        f.write(json.dumps(doc, indent=1))
    proc = subprocess.run([SG, "scan", "-r", rf, "--json=stream", *paths], cwd=ROOT,
                          capture_output=True, text=True, encoding="utf-8")
    if proc.returncode not in (0, 1) or (proc.stderr.strip() and not proc.stdout.strip()):
        print("   !! ast-grep stderr:", proc.stderr.strip()[:500])
    out = []
    for line in proc.stdout.splitlines():
        if not line.strip():
            continue
        m = json.loads(line)
        f = norm(m["file"])
        if not keep(f, scope):
            continue
        out.append({"file": f, "line": m["range"]["start"]["line"] + 1,
                    "end": m["range"]["end"]["line"] + 1,
                    "text": " ".join(m["text"].split())[:120],
                    "full": m["text"]})
    out.sort(key=lambda x: (x["file"], x["line"]))
    return out


def grep(pattern, paths, include=("*.cs",), scope="all", flags=("-rnHE",)):
    # Wzorzec z pliku (-f): MSYS grep.exe uruchomiony z procesu natywnego globbuje argumenty
    # zawierajace ?, *, [ i zjada przy tym ukosniki wsteczne.
    pf = os.path.join(RULES, "grep_pattern.txt")
    with open(pf, "w", encoding="utf-8", newline="\n") as f:
        f.write(pattern + "\n")
    args = [GREP, *flags, "-f", pf.replace("\\", "/")]
    for inc in include:
        args.append("--include=" + inc)
    args += paths
    proc = subprocess.run(args, cwd=ROOT, capture_output=True, text=True, encoding="utf-8")
    out = []
    for line in proc.stdout.splitlines():
        mm = re.match(r"^(.*?):(\d+):(.*)$", line)
        if not mm:
            continue
        f = norm(mm.group(1))
        if keep(f, scope):
            out.append({"file": f, "line": int(mm.group(2)), "text": mm.group(3).strip()[:120]})
    out.sort(key=lambda x: (x["file"], x["line"]))
    return out


def lines(res):
    return OrderedDict(((r["file"], r["line"]), r["text"]) for r in res)


def short(f):
    return f.replace("src/NzbDrone.Core.Test/", "Core.Test/").replace("src/NzbDrone.Core/", "Core/") \
        .replace("src/NzbDrone.Api.Test/", "Api.Test/").replace("src/Sonarr.Api.", "Api.") \
        .replace("frontend/src/", "fe/")


def show(title, res, limit=80, span=False):
    ls = lines(res)
    files = Counter(f for f, _ in ls)
    print(f"   {title}: {len(res)} dopasowan, {len(ls)} linii, {len(files)} plikow")
    ends = {(r["file"], r["line"]): r.get("end") for r in res}
    for (f, l), t in list(ls.items())[:limit]:
        rng = f"-{ends[(f, l)]}" if span and ends.get((f, l)) and ends[(f, l)] != l else ""
        print(f"      {short(f)}:{l}{rng}  {t}")
    if len(ls) > limit:
        print(f"      ... (+{len(ls) - limit})")
    return ls


def compare(sg_res, gr_res, label_sg="ast-grep", label_gr="grep"):
    a, b = set(lines(sg_res)), set(lines(gr_res))
    only_a, only_b = sorted(a - b), sorted(b - a)
    print(f"   porownanie: wspolne {len(a & b)}, tylko {label_sg} {len(only_a)}, tylko {label_gr} {len(only_b)}")
    gl = lines(gr_res)
    sl = lines(sg_res)
    for k in only_a:
        print(f"      tylko {label_sg}: {short(k[0])}:{k[1]}  {sl[k]}")
    for k in only_b:
        print(f"      tylko {label_gr}: {short(k[0])}:{k[1]}  {gl[k]}")


def zero(sg_res, gr_res, what):
    """Kazde zero z ast-grep potwierdzamy klasycznym grepem."""
    verdict = "zero potwierdzone grepem" if not sg_res and not gr_res else "ROZBIEZNOSC"
    print(f"   zero ({what}): ast-grep {len(sg_res)}, grep {len(gr_res)} -> {verdict}")
    for r in gr_res:
        print(f"      grep: {short(r['file'])}:{r['line']}  {r['text']}")


def ident(name_regex):
    return {"kind": "identifier", "regex": name_regex}


def member(name_regex, expr_regex=None, kind="member_access_expression"):
    alls = [{"has": {"field": "name", "regex": name_regex}}]
    if expr_regex:
        alls.append({"has": {"field": "expression", "regex": expr_regex}})
    return {"kind": kind, "all": alls}


def call(fn_rule):
    return {"kind": "invocation_expression", "has": dict(field="function", **fn_rule)}


def call_named(name_regex):
    """Wywolanie metody o nazwie name_regex: a.Name(...), a?.Name(...) albo Name(...).

    a?.Name(...) to w tree-sitter-c-sharp invocation_expression(function: conditional_access_expression(
    condition, member_binding_expression(name))); bez tej galezi R37 nie widzial model.Episodes?.GroupBy(...).
    """
    binding = {"kind": "member_binding_expression", "has": {"field": "name", "regex": name_regex}}
    return {"kind": "invocation_expression", "has": {"field": "function", "any": [
        {"kind": "member_access_expression", "has": {"field": "name", "regex": name_regex}},
        binding,
        {"kind": "conditional_access_expression", "has": binding},
        {"kind": "identifier", "regex": name_regex},
        {"kind": "generic_name", "regex": name_regex}]}}


def inside(rule, kind, name_regex):
    r = dict(rule)
    r["inside"] = {"kind": kind, "has": {"field": "name", "regex": name_regex}, "stopBy": "end"}
    return r


def inside_method(rule, method_regex):
    return inside(rule, "method_declaration", method_regex)


def inside_class(rule, class_regex):
    return inside(rule, "class_declaration", class_regex)


def prop_names(res):
    out = []
    for r in res:
        m = re.search(r"(\w+)\s*\{\s*get", r["full"]) or re.search(r"(\w+)\s*=>", r["full"])
        out.append(m.group(1) if m else r["text"])
    return out


TEST_ATTR = {"kind": "attribute", "has": {"field": "name", "regex": "^(Test|TestCase|TestCaseSource)$"}}
TEST_METHOD = {"kind": "method_declaration", "has": {"kind": "attribute_list", "has": TEST_ATTR}}

CHECKS = OrderedDict()


def check(cid):
    def deco(fn):
        CHECKS[cid] = fn
        return fn
    return deco


# ---------------------------------------------------------------------------------------------------
# R0: kontrola narzedzia
# ---------------------------------------------------------------------------------------------------
@check("R0")
def r0():
    print("R0  Kontrola narzedzia: pliki z wezlami ERROR w zakresie skanowanym przez R1-R38")
    scope_cs = [CORE + "/Parser", CORE + "/Download", CORE + "/MediaFiles/EpisodeImport", SPEC_DL, MIGR,
                CORE + "/Notifications", CORE + "/DecisionEngine", CORE + "/Datastore/TableMapping.cs",
                API3, API5, CORE_TEST + "/MediaFiles/EpisodeImport", CORE_TEST + "/Download",
                CORE_TEST + "/ParserTests", "src/NzbDrone.Api.Test"]
    a = sg({"kind": "ERROR"}, scope_cs, name="r0_cs")
    files = sorted(set(r["file"] for r in a))
    print(f"   C#: {len(a)} wezlow ERROR w {len(files)} plikach")
    for f in files:
        first = min(r["line"] for r in a if r["file"] == f)
        print(f"      {short(f)} (pierwszy od :{first})")
    for lang, inc in (("tsx", "*.tsx"), ("typescript", "*.ts")):
        t = sg({"kind": "ERROR"}, [FE], lang=lang, name="r0_" + lang)
        t = [r for r in t if r["file"].endswith(inc[1:])]
        print(f"   {lang}: {len(t)} wezlow ERROR w {len(set(r['file'] for r in t))} plikach")
    j = sg({"kind": "ERROR"}, [OPENAPI5, CORE + "/Localization/Core/en.json"], lang="json", name="r0_json")
    print(f"   json (openapi v5, en.json): {len(j)} wezlow ERROR")


# ---------------------------------------------------------------------------------------------------
# K6 (miejsce 1)
# ---------------------------------------------------------------------------------------------------
@check("R1")
def r1():
    print("R1  K6: ParseResource.cs:13 to jedyna wlasciwosc typu ParsedEpisodeInfo w API v3+v5; przypisania ParseController.cs:71,84")
    rule = {"kind": "property_declaration", "has": {"field": "type", "regex": r"^ParsedEpisodeInfo\??$"}}
    a = sg(rule, [API3, API5], scope="nontest", name="r1_prop")
    show("ast-grep wlasciwosci typu ParsedEpisodeInfo (API v3, v5)", a)
    g = grep(r"^\s*public\s+ParsedEpisodeInfo\??\s+\w+\s*\{", [API3, API5], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    b = sg({"kind": "assignment_expression", "has": {"field": "left", "regex": r"^ParsedEpisodeInfo$"}},
           [API5 + "/Parse/ParseController.cs"], name="r1_assign")
    show("ast-grep przypisania ParsedEpisodeInfo = ... w v5 ParseController", b)
    gb = grep(r"\bParsedEpisodeInfo\s*=[^=]", [API5 + "/Parse/ParseController.cs"])
    show("grep", gb, limit=0)
    compare(b, gb)


@check("R2")
def r2():
    print("R2  K6/K1: v5 Release/ParsedEpisodeInfoResource.cs:6-21 ma 13 wlasciwosci, bez ReleaseType i IsMultiSeason; FullSeason :11, SeasonNumbers :12")
    f = API5 + "/Release/ParsedEpisodeInfoResource.cs"
    cls = sg({"kind": "class_declaration", "has": {"field": "name", "regex": "^ParsedEpisodeInfoResource$"}}, [f],
             name="r2_cls")
    show("ast-grep klasa (zakres)", cls, span=True)
    a = sg(inside_class({"kind": "property_declaration"}, "^ParsedEpisodeInfoResource$"), [f], name="r2_props")
    show("ast-grep wlasciwosci", a)
    g = grep(r"^\s*public\s+\S+\s+\w+\s*\{\s*get;", [f])
    show("grep", g, limit=0)
    compare(a, g)
    names = prop_names(a)
    for n in ("ReleaseType", "IsMultiSeason"):
        print(f"   {n} w zasobie: {'TAK' if n in names else 'nie'}")
    z = sg(inside_class({"kind": "property_declaration", "has": {"field": "name", "regex": "^(ReleaseType|IsMultiSeason)$"}},
                        "^ParsedEpisodeInfoResource$"), [f], name="r2_zero")
    zero(z, grep(r"\b(ReleaseType|IsMultiSeason)\b", [f]), "ReleaseType/IsMultiSeason w v5 Release ParsedEpisodeInfoResource")


def _schema_props(schema):
    rule = {"kind": "pair", "inside": {"kind": "object", "inside": {
        "kind": "pair", "has": {"field": "key", "regex": '^"properties"$'},
        "inside": {"kind": "object", "inside": {"kind": "pair", "has": {"field": "key", "regex": f'^"{schema}"$'}}}}}}
    res = sg(rule, [OPENAPI5], lang="json", name="r3_" + schema)
    return res, [re.match(r'^\s*"(\w+)"', r["full"]).group(1) for r in res]


@check("R3")
def r3():
    print("R3  K6: schemat domenowy ParsedEpisodeInfo w openapi v5 ma 28 pol, zasob Release 13, brakuje 15 (lista w K6)")
    dom, dom_names = _schema_props("ParsedEpisodeInfo")
    res, res_names = _schema_props("ParsedEpisodeInfoResource")
    print(f"   ast-grep (json): ParsedEpisodeInfo {len(dom_names)} pol (od {short(OPENAPI5)}:{dom[0]['line'] if dom else '-'}),"
          f" ParsedEpisodeInfoResource {len(res_names)} pol")
    missing = [n for n in dom_names if n not in res_names]
    extra = [n for n in res_names if n not in dom_names]
    print(f"   brakuje w zasobie Release: {len(missing)}: {', '.join(missing)}")
    print(f"   sa w zasobie, a nie w domenie: {len(extra)}: {', '.join(extra)}")
    with open(os.path.join(ROOT, OPENAPI5), encoding="utf-8") as fh:
        doc = json.load(fh)
    sch = doc["components"]["schemas"]
    pj_dom = list(sch["ParsedEpisodeInfo"]["properties"])
    pj_res = list(sch["ParsedEpisodeInfoResource"]["properties"])
    print(f"   kontrola json.load: ParsedEpisodeInfo {len(pj_dom)}, ParsedEpisodeInfoResource {len(pj_res)}; "
          f"zgodnosc nazw z ast-grep: {pj_dom == dom_names and pj_res == res_names}")
    ro = [k for k, v in sch["ParsedEpisodeInfo"]["properties"].items() if v.get("readOnly")]
    print(f"   readOnly w schemacie domenowym: {len(ro)}: {', '.join(ro)}")
    c = sg(inside_class({"kind": "property_declaration", "has": {"kind": "modifier", "regex": "^public$"}},
                        "^ParsedEpisodeInfo$"), [CORE + "/Parser/Model/ParsedEpisodeInfo.cs"], name="r3_cs")
    print(f"   ast-grep: publiczne wlasciwosci klasy ParsedEpisodeInfo.cs: {len(c)}")
    g = grep(r"^\s*public\s+[^(]*\b\w+\s*(\{\s*get|=>)", [CORE + "/Parser/Model/ParsedEpisodeInfo.cs"])
    print(f"   grep: {len(g)}")
    compare(c, g)


@check("R4")
def r4():
    print("R4  K6: dwie klasy ParsedEpisodeInfoResource (para lustrzana v3 Parse / v5 Release); brak CustomSchemaIds w src")
    a = sg({"kind": "class_declaration", "has": {"field": "name", "regex": "^ParsedEpisodeInfoResource$"}}, [SRC],
           scope="nontest", name="r4_cls")
    show("ast-grep klasy", a)
    g = grep(r"\bclass\s+ParsedEpisodeInfoResource\b", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    z = sg({"any": [ident("^CustomSchemaIds$"), member("^CustomSchemaIds$")]}, [SRC], name="r4_csid")
    zero(z, grep(r"CustomSchemaIds", [SRC], include=("*.cs", "*.json", "*.props", "*.csproj")), "CustomSchemaIds w src")
    k = sg({"kind": "pair", "has": {"field": "key", "regex": '^"(ParsedEpisodeInfo|ParsedEpisodeInfoResource)"$'},
            "inside": {"kind": "object", "inside": {"kind": "pair", "has": {"field": "key", "regex": '^"schemas"$'}}}},
           [OPENAPI5], lang="json", name="r4_keys")
    print("   ast-grep (json) klucze schematow v5:")
    for r in k:
        print(f"      {short(r['file'])}:{r['line']}  {r['full'].split(':')[0].strip()}")


@check("R5")
def r5():
    print("R5  K6/K1: ParseResult.tsx czyta seriesTitleInfo.year (:58, bez ?.), .allTitles (:64), languages (:44), isMultiSeason (:37, :138); useParse.ts:7")
    f = FE + "/Parse/ParseResult.tsx"
    a = sg({"kind": "member_expression", "has": {"field": "object", "regex": "^seriesTitleInfo$"}}, [f], lang="tsx",
           name="r5_sti")
    ls = show("ast-grep seriesTitleInfo.<pole>", a)
    for r in a:
        print(f"      :{r['line']} {'z ?.' if '?.' in r['full'][:len('seriesTitleInfo') + 2] else 'bez ?. na seriesTitleInfo'}")
    g = grep(r"seriesTitleInfo\??\.", [f], include=("*.tsx",))
    show("grep", g, limit=0)
    compare(a, g)
    b = sg({"any": [{"kind": "identifier", "regex": "^isMultiSeason$"},
                    {"kind": "shorthand_property_identifier_pattern", "regex": "^isMultiSeason$"},
                    {"kind": "property_identifier", "regex": "^(languages)$"},
                    {"kind": "shorthand_property_identifier_pattern", "regex": "^languages$"}]},
           [f], lang="tsx", name="r5_ids")
    show("ast-grep isMultiSeason / languages", b)
    gb = grep(r"\b(isMultiSeason|languages)\b", [f], include=("*.tsx",))
    show("grep", gb, limit=0)
    compare(b, gb)
    c = sg({"kind": "string", "regex": "^'/parse'$"}, [FE + "/Parse/useParse.ts"], lang="typescript", name="r5_path")
    show("ast-grep '/parse' w useParse.ts", c)


@check("R6")
def r6():
    print("R6  K6: ParseModel.ts:15-39 to recznie pisany interfejs ParsedEpisodeInfo (bez generatora typow)")
    f = FE + "/Parse/ParseModel.ts"
    a = sg({"kind": "interface_declaration", "has": {"field": "name", "regex": "^ParsedEpisodeInfo$"}}, [f],
           lang="typescript", name="r6_if")
    show("ast-grep interfejs", a, span=True)
    p = sg({"kind": "property_signature", "inside": {"kind": "interface_body", "inside": {
        "kind": "interface_declaration", "has": {"field": "name", "regex": "^ParsedEpisodeInfo$"}}}}, [f],
           lang="typescript", name="r6_props")
    print(f"   ast-grep pola interfejsu: {len(p)}")
    z = sg({"kind": "import_statement", "regex": "(?i)openapi|generated"}, [FE], lang="tsx", name="r6_gen")
    zero(z, grep(r"from\s+['\"][^'\"]*(openapi|generated)", [FE], include=("*.ts", "*.tsx")),
         "import typow generowanych z openapi we frontendzie")


@check("R7")
def r7():
    print("R7  K6: v5 parse ma 0 testow; src/NzbDrone.Api.Test/v5 zawiera tylko Episodes i Queue")
    d = os.path.join(ROOT, "src/NzbDrone.Api.Test/v5")
    print(f"   katalogi v5: {sorted(os.listdir(d)) if os.path.isdir(d) else 'BRAK'}")
    z = sg({"any": [{"kind": "using_directive", "regex": r"Sonarr\.Api\.V5\.Parse"},
                    ident("^(ParseController|ParseResource)$")]}, [SRC], scope="test", name="r7")
    zero(z, grep(r"Sonarr\.Api\.V5\.Parse|\b(ParseController|ParseResource)\b", [SRC], scope="test"),
         "odwolania testow do v5 ParseController/ParseResource")


@check("R8")
def r8():
    print("R8  K6: ParsedEpisodeInfo jako JSON w bazie: PendingRelease.cs:12, TableMapping.cs:205")
    a = sg({"kind": "property_declaration", "has": {"field": "type", "regex": r"^ParsedEpisodeInfo\??$"}}, [CORE],
           name="r8_prop")
    show("ast-grep wlasciwosci typu ParsedEpisodeInfo w Core", a)
    b = sg({"kind": "object_creation_expression", "has": {"field": "type", "regex": r"^EmbeddedDocumentConverter<ParsedEpisodeInfo>$"}},
           [CORE + "/Datastore/TableMapping.cs"], name="r8_conv")
    show("ast-grep EmbeddedDocumentConverter<ParsedEpisodeInfo>", b)
    gb = grep(r"EmbeddedDocumentConverter<ParsedEpisodeInfo>", [CORE])
    show("grep", gb, limit=0)
    compare(b, gb)


# ---------------------------------------------------------------------------------------------------
# K11 (miejsce 2)
# ---------------------------------------------------------------------------------------------------
@check("R9")
def r9():
    print("R9  K11: VerifyImport w interfejsie (:24), cialo :225-297; wywolania: CompletedDownloadService i DownloadedEpisodesCommandService.cs:58, nie ManualImportService")
    d = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^VerifyImport$"}}, [CORE], name="r9_decl")
    show("ast-grep deklaracje", d, span=True)
    a = sg(call_named("^VerifyImport$"), [SRC], scope="nontest", name="r9_call")
    show("ast-grep wywolania", a)
    g = grep(r"\bVerifyImport\s*\(", [SRC], scope="nontest")
    g = [r for r in g if not re.search(r"\bbool\s+VerifyImport", r["text"])]
    show("grep (bez deklaracji)", g, limit=0)
    compare(a, g)
    z = sg(call_named("^VerifyImport$"), [MIS], name="r9_zero")
    zero(z, grep(r"VerifyImport", [MIS]), "VerifyImport w ManualImportService")


@check("R10")
def r10():
    print("R10 K11: para lustrzanych predykatow: count >= Math.Max(1, RemoteEpisode.Episodes.Count) w CDS:227-230 (bez ?.) i MIS:639-641 (?. i ?? 1)")
    rule = {"kind": "binary_expression",
            "has": {"field": "right", "kind": "invocation_expression", "regex": r"^Math\.Max\(\s*1\s*,"},
            "regex": r">="}
    a = sg(rule, [SRC], scope="nontest", name="r10")
    show("ast-grep x >= Math.Max(1, ...)", a, span=True)
    for r in a:
        tail = r["full"].split("Math.Max")[1]
        print(f"      {short(r['file'])}:{r['line']}  prawa strona: Math.Max{' '.join(tail.split())}"
              f"  null-safe: {'?.' in tail}")
    g = grep(r"Math\.Max\(\s*1\s*,", [SRC], scope="nontest")
    show("grep linie z Math.Max(1, (wyrazenie wieloliniowe: grep trafia w linie konca)", g, limit=0)
    print("   porownanie po plikach: ast-grep", sorted(set(short(r['file']) for r in a)),
          "| grep", sorted(set(short(r['file']) for r in g)))


@check("R11")
def r11():
    print("R11 K11: fallback z historii (ITrackedDownloadAlreadyImported.IsImported) tylko w CompletedDownloadService (:262-263)")
    a = sg(call_named("^IsImported$"), [SRC], scope="nontest", name="r11_call")
    show("ast-grep wywolania IsImported", a)
    g = grep(r"\.IsImported\s*\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    b = sg(ident("^ITrackedDownloadAlreadyImported$"), [SRC], scope="nontest", name="r11_type")
    show("ast-grep odwolania do ITrackedDownloadAlreadyImported", b)
    z = sg(ident("^(ITrackedDownloadAlreadyImported|_trackedDownloadAlreadyImported)$"), [MIS], name="r11_zero")
    zero(z, grep(r"TrackedDownloadAlreadyImported", [MIS]), "fallback z historii w ManualImportService")


@check("R12")
def r12():
    print("R12 K11: konstruktor ManualImportService nie przyjmuje ani IHistoryService, ani ICompletedDownloadService")
    a = sg({"kind": "parameter", "inside": {"kind": "constructor_declaration",
                                            "has": {"field": "name", "regex": "^ManualImportService$"}, "stopBy": "end"}},
           [MIS], name="r12_params")
    show("ast-grep parametry konstruktora", a, limit=0)
    print("      typy:", ", ".join(r["text"].split()[0] for r in a))
    z = [r for r in a if re.match(r"(IHistoryService|ICompletedDownloadService)\b", r["text"])]
    zero(z, grep(r"\b(IHistoryService|ICompletedDownloadService)\b", [MIS]),
         "IHistoryService/ICompletedDownloadService w ManualImportService")


@check("R13")
def r13():
    print("R13 K11: DownloadCompletedEvent: 2 miejsca publikacji (CDS:244-248, MIS:646-649), 3 handlery (DownloadEventHub, DownloadHistoryService, NotificationService)")
    a = sg({"kind": "object_creation_expression", "has": {"field": "type", "regex": "^DownloadCompletedEvent$"}},
           [SRC], scope="nontest", name="r13_new")
    show("ast-grep new DownloadCompletedEvent", a, span=True)
    g = grep(r"new\s+DownloadCompletedEvent\s*\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    h = sg({"kind": "class_declaration", "has": {"kind": "base_list", "regex": r"IHandle<DownloadCompletedEvent>"}},
           [SRC], scope="nontest", name="r13_h")
    h = [dict(r, text=re.search(r"class\s+(\w+)", r["full"]).group(1)) for r in h]
    show("ast-grep klasy z IHandle<DownloadCompletedEvent>", h)
    gh = grep(r"IHandle<DownloadCompletedEvent>", [SRC], scope="nontest")
    print("   grep pliki:", sorted(set(short(r["file"]) for r in gh)))


def _test_methods(path, name="tm"):
    return sg(TEST_METHOD, [path], name=name)


@check("R14")
def r14():
    print("R14 K11: ImportFixture.cs 18 [Test]; MultiSeasonImportFixture.cs:171,197,213; ManualImportCompletionFixture.cs:103 (1 test); ManualImportService 3 testy")
    imp = [f for f in glob.glob(os.path.join(ROOT, CORE_TEST, "**", "ImportFixture.cs"), recursive=True)]
    for p in [norm(x) for x in imp] + [MSI_FX, CORE_TEST + "/MediaFiles/EpisodeImport/Manual/ManualImportCompletionFixture.cs",
                                     CORE_TEST + "/MediaFiles/EpisodeImport/Manual/ManualImportServiceFixture.cs"]:
        a = sg(TEST_ATTR, [p], name="r14_attr")
        at = Counter(re.match(r"\w+", r["text"]).group(0) for r in a)
        m = _test_methods(p, name="r14_m")
        names = [(r["line"], re.search(r"void\s+(\w+)", r["full"]).group(1)) for r in m]
        g = grep(r"\[Test\]", [p])
        print(f"   {short(p)}: atrybuty {dict(at)}, metody testowe {len(m)}; grep [Test]: {len(g)}")
        for ln, n in names:
            # linia deklaracji metody (po atrybutach)
            decl = next((i for i, t in enumerate(open(os.path.join(ROOT, p), encoding='utf-8-sig').read().splitlines()[ln - 1:], ln)
                         if re.search(r"\bvoid\s+" + n + r"\b", t)), ln)
            print(f"      :{decl}  {n}")


# ---------------------------------------------------------------------------------------------------
# K8 (miejsce 3)
# ---------------------------------------------------------------------------------------------------
@check("R15")
def r15():
    print("R15 K8: konstruktor MultiSeasonPackSpecification przyjmuje tylko Logger (:17-20)")
    a = sg({"kind": "parameter", "inside": {"kind": "constructor_declaration",
                                            "has": {"field": "name", "regex": "^MultiSeasonPackSpecification$"}, "stopBy": "end"}},
           [MSPS], name="r15")
    show("ast-grep parametry konstruktora", a)
    c = sg({"kind": "constructor_declaration", "has": {"field": "name", "regex": "^MultiSeasonPackSpecification$"}}, [MSPS],
           name="r15_c")
    show("ast-grep konstruktor (zakres)", c, span=True)


@check("R16")
def r16():
    print("R16 K8: MaxFolderDepth = 3 (:13), petla depth < MaxFolderDepth (:84) w GetFolderSeason (:80-108); GetFolderSeason ma 1 wywolanie")
    a = sg({"kind": "field_declaration", "regex": r"\bMaxFolderDepth\s*=\s*\d+"}, [MSPS], name="r16_f")
    show("ast-grep stala", a)
    b = inside_method({"kind": "for_statement"}, "^GetFolderSeason$")
    b = sg(b, [MSPS], name="r16_for")
    for r in b:
        print(f"   ast-grep petla: {short(r['file'])}:{r['line']}-{r['end']}  {r['text'][:70]}")
    m = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^GetFolderSeason$"}}, [MSPS], name="r16_m")
    show("ast-grep GetFolderSeason (zakres)", m, span=True)
    c = sg(call_named("^GetFolderSeason$"), [SRC], scope="nontest", name="r16_call")
    show("ast-grep wywolania GetFolderSeason", c)
    g = grep(r"\bGetFolderSeason\s*\(", [SRC], scope="nontest")
    g = [r for r in g if "static" not in r["text"]]
    show("grep (bez deklaracji)", g, limit=0)
    compare(c, g)


STATIC_PARSERS = r"^(Parser\.Parser|Parser|QualityParser|LanguageParser|ReleaseGroupParser|SceneChecker)$"


@check("R17")
def r17():
    print("R17 K8: statyczne parsery w EpisodeImport/Specifications tylko MSPS:90 i :98 (oba w petli GetFolderSeason); MatchesFolderSpecification uzywa IParsingService")
    rule = call({"kind": "member_access_expression", "has": {"field": "expression", "regex": STATIC_PARSERS}})
    a = sg(rule, [SPEC_IMPORT], name="r17")
    show("ast-grep", a)
    g = grep(r"\b(Parser\.Parser|QualityParser|LanguageParser|ReleaseGroupParser|SceneChecker)\.\w+\s*\(", [SPEC_IMPORT])
    show("grep", g, limit=0)
    compare(a, g)
    loop = sg(dict(rule, inside={"kind": "for_statement", "stopBy": "end"}), [MSPS], name="r17_loop")
    show("  w tym wewnatrz petli for", loop)
    mf = sg({"kind": "parameter", "has": {"field": "type", "regex": "^IParsingService$"},
             "inside": {"kind": "constructor_declaration", "stopBy": "end"}},
            [SPEC_IMPORT + "/MatchesFolderSpecification.cs"], name="r17_mf")
    show("ast-grep MatchesFolderSpecification: parametr IParsingService", mf)
    ctx = sg(rule, [CORE + "/MediaFiles"], name="r17_ctx")
    print("   kontekst: statyczne parsery w MediaFiles poza Specifications (pliki):")
    for f, n in sorted(Counter(r["file"] for r in ctx if "/Specifications/" not in r["file"]).items()):
        print(f"      {short(f)}: {n}")


@check("R18")
def r18():
    print("R18 K8: ParseSeasonFolder woła ParseTitle (Parser.cs:711); IParsingService (ParsingService.cs:14-24) nie opakowuje ParseTitle ani ParseSeasonFolder")
    a = sg(inside_method(call_named("^ParseTitle$"), "^ParseSeasonFolder$"), [PARSER], name="r18_pt")
    show("ast-grep ParseTitle wewnatrz ParseSeasonFolder", a)
    m = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^ParseSeasonFolder$"}}, [PARSER], name="r18_m")
    show("ast-grep ParseSeasonFolder (zakres)", m, span=True)
    i = sg({"kind": "interface_declaration", "has": {"field": "name", "regex": "^IParsingService$"}}, [PSVC], name="r18_if")
    show("ast-grep IParsingService (zakres)", i, span=True)
    ms = sg(inside({"kind": "method_declaration"}, "interface_declaration", "^IParsingService$"), [PSVC], name="r18_ms")
    names = [re.search(r"(\w+)\s*\(", r["full"]).group(1) for r in ms]
    print(f"   metody IParsingService ({len(names)}): {', '.join(names)}")
    z = [n for n in names if n in ("ParseTitle", "ParseSeasonFolder")]
    zero(z, [r for r in grep(r"\b(ParseTitle|ParseSeasonFolder)\b", [PSVC])
             if i and i[0]["line"] <= r["line"] <= i[0]["end"]], "ParseTitle/ParseSeasonFolder w IParsingService")


@check("R19")
def r19():
    print("R19 K8: szew agregatorow: IAggregateLocalEpisode (:6) jako IEnumerable<> w AggregationService.cs:22,28; Augment wolaja ImportDecisionMaker.cs:124 i ManualImportService.cs:185")
    d = sg({"kind": "interface_declaration", "has": {"field": "name", "regex": "^IAggregateLocalEpisode$"}}, [CORE],
           name="r19_if")
    show("ast-grep interfejs", d)
    e = sg({"kind": "generic_name", "regex": r"^IEnumerable<IAggregateLocalEpisode>$"}, [CORE], name="r19_ie")
    show("ast-grep IEnumerable<IAggregateLocalEpisode>", e)
    ge = grep(r"IEnumerable<IAggregateLocalEpisode>", [CORE])
    show("grep", ge, limit=0)
    compare(e, ge)
    impl = sg({"kind": "class_declaration", "has": {"kind": "base_list", "regex": r"\bIAggregateLocalEpisode\b"}}, [CORE],
              name="r19_impl")
    print(f"   ast-grep implementacje IAggregateLocalEpisode: {len(impl)}: "
          f"{', '.join(re.search(r'class\s+(\w+)', r['full']).group(1) for r in impl)}")
    a = sg(call({"kind": "member_access_expression", "all": [{"has": {"field": "name", "regex": "^Augment$"}},
                                                              {"has": {"field": "expression", "regex": "^_aggregationService$"}}]}),
           [SRC], scope="nontest", name="r19_aug")
    show("ast-grep _aggregationService.Augment(...)", a)
    g = grep(r"_aggregationService\.Augment\s*\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("R20")
def r20():
    print("R20 K8: MultiSeasonPackSpecificationFixture: 13 metod (:46-160); statyczny parser w testach :27-28,34,48,84; limit glebokosci bez testu")
    m = _test_methods(MSPS_FX, name="r20_m")
    src_lines = open(os.path.join(ROOT, MSPS_FX), encoding="utf-8-sig").read().splitlines()
    decl = []
    for r in m:
        n = re.search(r"void\s+(\w+)", r["full"]).group(1)
        ln = next(i for i, t in enumerate(src_lines[r["line"] - 1:], r["line"]) if re.search(r"\bvoid\s+" + n + r"\b", t))
        decl.append((ln, r["end"], n))
    print(f"   ast-grep metody testowe: {len(m)}; deklaracje od :{decl[0][0]} do konca :{decl[-1][1]}")
    for ln, end, n in decl:
        print(f"      :{ln}-{end}  {n}")
    g = grep(r"^\s*\[(Test|TestCase)", [MSPS_FX])
    print(f"   grep atrybutow [Test]/[TestCase]: {len(g)} (TestCase sa per przypadek, nie per metode)")
    rule = call({"kind": "member_access_expression", "has": {"field": "expression", "regex": STATIC_PARSERS}})
    a = sg(rule, [MSPS_FX], name="r20_p")
    show("ast-grep statyczny parser w fixture", a)
    gp = grep(r"\bParser\.Parser\.\w+\s*\(", [MSPS_FX])
    show("grep", gp, limit=0)
    compare(a, gp)
    print("   glebokosc folderu sezonu w sciezkach testowych (0 = folder rodzica pliku):")
    strs = sg({"kind": "verbatim_string_literal"}, [MSPS_FX], name="r20_str")
    strs += sg({"kind": "string_literal", "regex": r"\\\\"}, [MSPS_FX], name="r20_str2")
    for r in sorted(strs, key=lambda x: x["line"]):
        s = r["full"].lstrip("@").strip('"')
        parts = [p for p in re.split(r"[\\/]+", s) if p]
        folders = parts[:-1][::-1]
        depth = next((i for i, p in enumerate(folders) if re.match(r"(?i)^season\s*\d+$", p)), None)
        if len(parts) > 2:
            print(f"      :{r['line']}  glebokosc={depth}  {s[:90]}")


@check("R21")
def r21():
    print("R21 K8: MultiSeasonImportFixture.cs:146-151 ustawia agregatory na sztywno (3)")
    a = sg({"kind": "invocation_expression", "regex": r"^Mocker\.SetConstant<IEnumerable<IAggregateLocalEpisode>>"},
           [MSI_FX], name="r21")
    show("ast-grep SetConstant<IEnumerable<IAggregateLocalEpisode>>", a, span=True)
    r = sg({"kind": "invocation_expression", "regex": r"^Mocker\.Resolve<Aggregate\w+>\(\)$",
            "inside": {"kind": "invocation_expression", "regex": r"^Mocker\.SetConstant<IEnumerable<IAggregateLocalEpisode>>",
                       "stopBy": "end"}}, [MSI_FX], name="r21_r")
    show("  agregatory w tablicy", r)


# ---------------------------------------------------------------------------------------------------
# K7 (zatrzymane)
# ---------------------------------------------------------------------------------------------------
@check("R22")
def r22():
    print("R22 K7: 38 implementacji IDownloadDecisionEngineSpecification: 6 Temporary, 32 Permanent")
    cls = sg({"kind": "class_declaration", "has": {"kind": "base_list", "regex": r"\bIDownloadDecisionEngineSpecification\b"}},
             [SRC], scope="nontest", name="r22_cls")
    print(f"   ast-grep klasy implementujace: {len(cls)} (w {len(set(os.path.dirname(r['file']) for r in cls))} katalogach)")
    prop = sg(inside({"kind": "property_declaration", "has": {"field": "name", "regex": "^Type$"}},
                     "class_declaration", ".*"), [SRC], scope="nontest", name="r22_type")
    by_file = {}
    for r in prop:
        m = re.search(r"RejectionType\.(\w+)", r["full"])
        if m:
            by_file[r["file"]] = (r["line"], m.group(1))
    kinds = Counter()
    temp = []
    for c in cls:
        t = by_file.get(c["file"])
        kinds[t[1] if t else "BRAK"] += 1
        if t and t[1] == "Temporary":
            temp.append(f"{os.path.basename(c['file'])}:{t[0]}")
    print(f"   typy odrzucenia: {dict(kinds)}")
    print(f"   Temporary: {', '.join(temp)}")
    g = grep(r":\s*IDownloadDecisionEngineSpecification\b", [SRC], scope="nontest")
    gt = grep(r"RejectionType\s+Type\s*=>\s*RejectionType\.(Permanent|Temporary)", [SPEC_DL])
    print(f"   grep ': IDownloadDecisionEngineSpecification': {len(g)}; grep 'Type => RejectionType.X' w DecisionEngine/Specifications: "
          f"{len(gt)} ({dict(Counter(re.search(r'RejectionType\.(\w+)', r['text']).group(1) for r in gt))})")
    compare([dict(r, line=0) for r in cls], [dict(r, line=0) for r in g], "ast-grep(pliki)", "grep(pliki)")


@check("R23")
def r23():
    print("R23 K7: RejectionType ma tylko Permanent i Temporary (RejectionType.cs:5-6)")
    a = sg(inside({"kind": "enum_member_declaration"}, "enum_declaration", "^RejectionType$"), [CORE], name="r23")
    show("ast-grep czlonkowie enuma", a)


@check("R24")
def r24():
    print("R24 K7: MultiSeasonSpecification: Type => Permanent (:16), IsSatisfiedBy nie czyta information (:18-24); InteractiveSearch czytaja PendingSpecification.cs:27,32 i DelaySpecification.cs:34")
    f = SPEC_DL + "/MultiSeasonSpecification.cs"
    t = sg({"kind": "property_declaration", "has": {"field": "name", "regex": "^Type$"}}, [f], name="r24_t")
    show("ast-grep Type", t)
    m = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^IsSatisfiedBy$"}}, [f], name="r24_m")
    show("ast-grep IsSatisfiedBy (zakres)", m, span=True)
    z = sg(inside_method({"kind": "identifier", "regex": "^information$", "not": {"inside": {"kind": "parameter"}}},
                         "^IsSatisfiedBy$"), [f], name="r24_info")
    zero(z, [r for r in grep(r"\binformation\b", [f]) if "ReleaseDecisionInformation information" not in r["text"]],
         "uzycia parametru information w MultiSeasonSpecification.IsSatisfiedBy")
    rs = sg(member("^ReleaseSource$", "^subject$"), [SPEC_DL + "/RssSync/PendingSpecification.cs"], name="r24_rs")
    show("ast-grep PendingSpecification: subject.ReleaseSource", rs)
    # identyfikator lapie i a.InteractiveSearch, i wzorzec wlasciwosci "is { InteractiveSearch: true }";
    # pierwsza wersja (member_access .InteractiveSearch) dala 0, bo specyfikacje uzywaja wzorca wlasciwosci
    a = sg(ident("^(InteractiveSearch|UserInvokedSearch)$"), [SPEC_DL], name="r24_is")
    show("ast-grep InteractiveSearch / UserInvokedSearch w DecisionEngine/Specifications", a)
    g = grep(r"\b(InteractiveSearch|UserInvokedSearch)\b", [SPEC_DL])
    show("grep", g, limit=0)
    compare(a, g)


@check("R25")
def r25():
    print("R25 K7: DownloadRelease (V5 :88-188, V3 :71-169) nie czyta ani Rejections, ani DownloadAllowed; cache trzyma RemoteEpisode (V5 :282 Set, :90 Find)")
    files = [API5 + "/Release/ReleaseController.cs", API3 + "/Indexers/ReleaseController.cs"]
    m = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^DownloadRelease$"}}, files, name="r25_m")
    show("ast-grep DownloadRelease (zakres)", m, span=True)
    a = sg(inside_method({"any": [member("^(Rejections|DownloadAllowed|Approved|Rejected|TemporarilyRejected)$"),
                                  {"kind": "identifier", "regex": "^(Rejections|DownloadAllowed)$"}]}, "^DownloadRelease$"),
           files, name="r25_rd")
    show("ast-grep Rejections/DownloadAllowed/Approved/Rejected wewnatrz DownloadRelease", a)
    for r in a:
        ctx = sg({"kind": "assignment_expression", "regex": r"DownloadAllowed\s*=\s*remoteEpisode\.DownloadAllowed",
                  "inside": {"kind": "object_creation_expression", "stopBy": "end",
                             "has": {"field": "type", "regex": "^RemoteEpisode$"}}}, [r["file"]], name="r25_ctx")
        print(f"      {short(r['file'])}:{r['line']}  rola: "
              f"{'kopia do klonu new RemoteEpisode {...} (bez warunku)' if any(c['line'] == r['line'] for c in ctx) else 'INNA'}")
    br = sg(inside_method({"any": [{"kind": "if_statement", "has": {"field": "condition", "regex": r"DownloadAllowed|Rejections|Rejected"}},
                                   {"kind": "conditional_expression", "regex": r"DownloadAllowed|Rejections"}]}, "^DownloadRelease$"),
            files, name="r25_if")
    zero(br, [r for r in grep(r"if\s*\(.*(DownloadAllowed|Rejections|Rejected)", files)],
         "warunki (if/?:) na DownloadAllowed/Rejections w DownloadRelease")
    c = sg(call({"kind": "member_access_expression", "all": [{"has": {"field": "expression", "regex": "^_remoteEpisodeCache$"}},
                                                              {"has": {"field": "name", "regex": "^(Set|Find|Get)$"}}]}),
           files, name="r25_cache")
    show("ast-grep _remoteEpisodeCache.Set/Find", c)
    gc = grep(r"_remoteEpisodeCache\.(Set|Find|Get)\s*\(", files)
    compare(c, gc)
    nf = sg(inside_method({"kind": "if_statement", "has": {"field": "condition", "regex": r"^remoteEpisode\.Episodes\.Empty\(\)$"}},
                          "^DownloadRelease$"), files, name="r25_404")
    show("ast-grep if (remoteEpisode.Episodes.Empty()) w DownloadRelease", nf, span=True)


@check("R26")
def r26():
    print("R26 K7: DownloadAllowed = Episodes.Any() (DownloadDecisionMaker.cs:134) to jedyny producent DownloadAllowed w Core")
    a = sg({"kind": "assignment_expression", "has": {"field": "left", "regex": r"(^|\.)DownloadAllowed$"}}, [SRC],
           scope="nontest", name="r26")
    show("ast-grep przypisania DownloadAllowed", a)
    g = grep(r"DownloadAllowed\s*=[^=]", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


# ---------------------------------------------------------------------------------------------------
# K4 (zatrzymane)
# ---------------------------------------------------------------------------------------------------
@check("R27")
def r27():
    print("R27 K4: 21 odczytow pierwszego sezonu; zaden w specyfikacji; FindSceneMappings(IEnumerable<int>) wolane tylko w ParsingService.cs:411; odczyty MappedSeasonNumber")
    rule = {"any": [
        call(dict(kind="member_access_expression", all=[
            {"has": {"field": "name", "regex": "^(First|FirstOrDefault|Single|SingleOrDefault|Min|ElementAt)$"}},
            {"has": {"field": "expression", "regex": "SeasonNumbers$"}}])),
        {"kind": "element_access_expression", "regex": r"SeasonNumbers\s*\["},
    ]}
    a = sg(rule, [SRC], scope="nontest", name="r27")
    ls = show("ast-grep", a)
    g = grep(r"SeasonNumbers\??\.(First|FirstOrDefault|Single|SingleOrDefault|Min|ElementAt)\(|SeasonNumbers\[",
             [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    spec = [k for k in ls if "/Specifications/" in k[0]]
    print(f"   w katalogach Specifications: {len(spec)}")
    print("   per plik:", dict(Counter(short(f) for f, _ in ls)))
    f = sg(call_named("^FindSceneMappings$"), [SRC], scope="nontest", name="r27_fsm")
    show("ast-grep wywolania FindSceneMappings", f)
    gf = grep(r"\bFindSceneMappings\s*\(", [SRC], scope="nontest")
    gf = [r for r in gf if not re.search(r"(List|IEnumerable|IList)<\w+>\s+FindSceneMappings", r["text"])]
    compare(f, gf)
    ms = sg({"any": [member("^MappedSeasonNumber$"), {"kind": "member_binding_expression",
                                                      "has": {"field": "name", "regex": "^MappedSeasonNumber$"}}]},
            [SRC], scope="nontest", name="r27_msn")
    reads = []
    for r in ms:
        w = sg({"kind": "assignment_expression", "has": {"field": "left", "regex": r"MappedSeasonNumber$"}}, [r["file"]],
               name="r27_w")
        if not any(x["line"] == r["line"] for x in w):
            reads.append(r)
    show("ast-grep odczyty MappedSeasonNumber (bez przypisan)", reads)


@check("R28")
def r28():
    print("R28 K4: regule 'pierwszy sezon' przypinaja GetEpisodesFixture.cs:739-755,757-768 i MapFixture.cs:435-459,463-477")
    for fname, ranges in (("GetEpisodesFixture.cs", [(739, 755), (757, 768)]), ("MapFixture.cs", [(435, 459), (463, 477)])):
        p = [norm(x) for x in glob.glob(os.path.join(ROOT, CORE_TEST, "**", fname), recursive=True)
             if "ParsingServiceTests" in x]
        for path in p:
            m = _test_methods(path, name="r28")
            for lo, hi in ranges:
                hit = [r for r in m if r["line"] <= hi and r["end"] >= lo]
                for r in hit:
                    n = re.search(r"void\s+(\w+)", r["full"]).group(1)
                    print(f"   {short(path)} (raport :{lo}-{hi}) -> ast-grep metoda :{r['line']}-{r['end']} {n}")
                if not hit:
                    print(f"   {short(path)} (raport :{lo}-{hi}) -> BRAK metody testowej")


# ---------------------------------------------------------------------------------------------------
# K1 (odlozony), K9, K10, K2, K3, K5 (odrzucone)
# ---------------------------------------------------------------------------------------------------
@check("R29")
def r29():
    print("R29 K1: frontend liczy wlasne warunki w 7 liniach w 6 plikach; [...new Set(...seasonNumber)].sort w 3 plikach; backend NotificationService.cs:65, Discord.cs:731-733, Slack.cs:287-289")
    # lewa strona: a.length, a?.length albo (a?.length ?? 0); pierwsza wersja reguly (tylko member_expression)
    # nie widziala SelectEpisodeModalContent.tsx:102, bo tam lewa strona to parenthesized_expression
    rule = {"kind": "binary_expression", "regex": r">\s*1$",
            "has": {"field": "left", "regex": r"(?i)season\w*\??\.length(\s*\?\?\s*0\))?$"}}
    a = []
    for lang in ("tsx", "typescript"):
        a += [r for r in sg(rule, [FE], lang=lang, name="r29_" + lang) if r["file"].endswith(".tsx" if lang == "tsx" else ".ts")]
    a.sort(key=lambda x: (x["file"], x["line"]))
    show("ast-grep <season...>.length > 1", a)
    g = grep(r"[sS]eason\w*\??\.length(\s*\?\?\s*0\))?\s*>\s*1", [FE], include=("*.ts", "*.tsx"))
    show("grep", g, limit=0)
    compare(a, g)
    s = []
    srule = {"kind": "call_expression", "has": {"field": "function", "kind": "member_expression",
                                                "regex": r"\.sort$", "has": {"field": "object", "kind": "array",
                                                                             "has": {"kind": "spread_element", "regex": r"new Set\("}}}}
    for lang in ("tsx", "typescript"):
        s += [r for r in sg(srule, [FE], lang=lang, name="r29s_" + lang) if r["file"].endswith(".tsx" if lang == "tsx" else ".ts")]
    s = [r for r in s if "season" in r["full"].lower()]
    show("ast-grep [...new Set(...season...)].sort(...)", s)
    gs = grep(r"\[\.\.\.new Set\(", [FE], include=("*.ts", "*.tsx"))
    print("   grep '[...new Set(' (pliki):", sorted(set(short(r["file"]) for r in gs)))
    b = sg({"kind": "binary_expression", "regex": r">\s*1$", "has": {"field": "left", "regex": r"(Count\(\)|Count)$"},
            "inside": {"kind": "method_declaration", "stopBy": "end", "regex": r"SeasonNumber"}},
           [CORE + "/Notifications"], name="r29_be")
    show("ast-grep backend Notifications: ...Count(>) > 1 w metodach z SeasonNumber", b)
    d = sg(call({"kind": "member_access_expression", "has": {"field": "name", "regex": "^Order$"},
                 "regex": r"Distinct\(\)\s*\.\s*Order$"}), [CORE + "/Notifications", CORE + "/Parser/SeasonNumbersFormatter.cs"],
           name="r29_do")
    show("ast-grep Distinct().Order()", d)


@check("R30")
def r30():
    print("R30 K9: 8 wywolan statycznego parsera w 6 migracjach; migracji z zywa logika domeny 8 (z 163 i 166); 110 regexow w Parser.cs:21-469; ok. 2,8 tys. linii parserow; fixture'y 195/198/203/237, brak 053/204")
    rule = call({"kind": "member_access_expression", "has": {"field": "expression", "regex": r"^(Parser\.Parser|[A-Z]\w+)$"}})
    a = sg(rule, [MIGR], name="r30_all")
    recv = Counter()
    for r in a:
        m = re.match(r"^((?:Parser\.Parser)|[A-Z]\w+)\.", r["full"])
        if m:
            recv[m.group(1)] += 1
    print("   ast-grep odbiorcy wywolan statycznych (Typ.Metoda) w migracjach:", dict(recv.most_common()))
    infra = {"Create", "Alter", "Delete", "Execute", "Insert", "Update", "Rename", "IfDatabase", "Schema",
             "Path", "Json", "JsonSerializer", "String", "Math", "Convert", "Enum", "DateTime", "TimeSpan", "Guid",
             "Regex", "Environment", "File", "Directory", "Encoding", "Enumerable", "STJson", "Task", "BitConverter",
             "StringComparer", "CultureInfo", "Int32", "Uri", "Array", "Activator", "Console", "Debug", "Expression",
             "Thread", "Lazy", "Type", "Nullable", "Char", "Double", "Decimal", "Boolean", "Object", "Assembly", "SqlMapper",
             "JsonNode", "JsonDocument", "JsonValue", "JsonArray", "JsonObject", "JsonSerializerOptions", "Logger", "LogManager",
             "Directory", "PathExtensions", "OsInfo", "XDocument", "XElement", "HttpUtility", "WebUtility", "Dictionary", "List"}
    dom = [r for r in a if re.match(r"^((?:Parser\.Parser)|[A-Z]\w+)\.", r["full"])
           and re.match(r"^((?:Parser\.Parser)|[A-Z]\w+)\.", r["full"]).group(1) not in infra]
    show("  po odfiltrowaniu infrastruktury migracji i BCL (do recznej oceny)", dom)
    parsers = [r for r in dom if re.match(r"^(Parser\.Parser|LanguageParser|QualityParser|ReleaseGroupParser)\.", r["full"])]
    print(f"   statyczne parsery: {len(parsers)} wywolan w {len(set(r['file'] for r in parsers))} migracjach")
    gp = grep(r"\b(Parser\.Parser|LanguageParser|QualityParser|ReleaseGroupParser)\.\w+\s*\(", [MIGR])
    compare(parsers, gp)
    domain_types = r"^(Parser\.Parser|LanguageParser|QualityParser|ReleaseGroupParser|VideoFileInfoReader|FileExtensions|SeriesTitleNormalizer|SceneChecker|SeasonNumbersFormatter)\."
    lang = sorted(set(os.path.basename(r["file"])[:3] for r in dom if r["full"].startswith("Language.")))
    print(f"   Language.FindById (NzbDrone.Core.Languages, statyczna lista jezykow domeny): migracje {', '.join(lang)}")
    dm = sorted(set(os.path.basename(r["file"])[:3] for r in dom if re.match(domain_types, r["full"])))
    print(f"   migracje z wywolaniem zywej logiki domeny (lista typow domenowych): {len(dm)}: {', '.join(dm)}")
    gd = grep(r"\b(Parser\.Parser|LanguageParser|QualityParser|ReleaseGroupParser|VideoFileInfoReader|FileExtensions|SeriesTitleNormalizer|SceneChecker|SeasonNumbersFormatter)\.\w+\s*\(", [MIGR])
    print(f"   grep: {len(set(os.path.basename(r['file'])[:3] for r in gd))} migracji: "
          f"{', '.join(sorted(set(os.path.basename(r['file'])[:3] for r in gd)))}")
    rx = sg({"kind": "object_creation_expression", "has": {"field": "type", "regex": "^Regex$"}}, [PARSER], name="r30_rx")
    in_rng = [r for r in rx if 21 <= r["line"] <= 469]
    print(f"   ast-grep new Regex(...) w Parser.cs: {len(rx)}; w liniach 21-469: {len(in_rng)}; zakres: :{rx[0]['line']}-:{rx[-1]['line']}")
    grx = grep(r"new Regex\(", [PARSER])
    print(f"   grep 'new Regex(' w Parser.cs: {len(grx)}; w 21-469: {len([r for r in grx if 21 <= r['line'] <= 469])}")
    compare(rx, grx)
    arr = sg({"kind": "variable_declarator", "regex": r"^ReportTitleRegex\b"}, [PARSER], name="r30_arr")
    for r in arr:
        n = len([x for x in rx if r["line"] <= x["line"] <= r["end"]])
        print(f"   ast-grep tablica ReportTitleRegex: :{r['line']}-{r['end']}, aktywnych new Regex: {n}")
    total = 0
    for f in ("Parser.cs", "LanguageParser.cs", "QualityParser.cs", "ReleaseGroupParser.cs", "ParserCommon.cs"):
        p = os.path.join(ROOT, CORE, "Parser", f)
        n = sum(1 for _ in open(p, encoding="utf-8-sig")) if os.path.exists(p) else 0
        total += n
        print(f"      {f}: {n} linii")
    print(f"   razem: {total} linii")
    fx = sorted(os.path.basename(x)[:3] for x in glob.glob(os.path.join(ROOT, CORE_TEST, "Datastore", "Migration", "*Fixture.cs")))
    for mnum in ("053", "163", "166", "195", "198", "203", "204", "237"):
        print(f"      fixture migracji {mnum}: {'TAK' if mnum in fx else 'brak'}")


@check("R31")
def r31():
    print("R31 K10: filtr po enumie tylko MIS:201; RejectedImportService.cs:33,41,47,53; CDS 0 odwolan do ImportRejectionReason; ImportRejection ma tylko Reason i Type; ManualImportResource.cs:79; new ImportDecision(localEpisode) :573; InvalidSeasonOrEpisode tylko w prywatnym GetDecision (:126-139); skan MIS:292,367")
    cmp_rule = {"kind": "binary_expression", "regex": r"^[\s\S]*(==|!=)\s*ImportRejectionReason\.\w+$"}
    a = sg(cmp_rule, [SRC], scope="nontest", name="r31_cmp")
    show("ast-grep porownania z ImportRejectionReason.X", a)
    g = grep(r"(==|!=)\s*ImportRejectionReason\.\w+", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    lam = sg({"kind": "lambda_expression", "regex": r"\.Reason\s*(==|!=)\s*ImportRejectionReason\."}, [SRC], scope="nontest",
             name="r31_lam")
    show("  filtry (lambda na .Reason)", lam)
    rr = sg({"kind": "variable_declarator", "regex": r"Rejections\.FirstOrDefault\(\)\?\.Reason"},
            [CORE + "/Download/RejectedImportService.cs"], name="r31_rr")
    show("  RejectedImportService: zrodlo rejectionReason", rr)
    z = sg({"any": [ident("^ImportRejectionReason$"), member(".*", "^ImportRejectionReason$")]}, [CDS], name="r31_zero")
    zero(z, grep(r"ImportRejectionReason", [CDS]), "ImportRejectionReason w CompletedDownloadService.cs")
    p = sg(inside_class({"kind": "property_declaration"}, r"^(Rejection|ImportRejection)$"),
           [CORE + "/DecisionEngine/Rejection.cs", CORE + "/MediaFiles/EpisodeImport/ImportRejection.cs"], name="r31_props")
    print(f"   ast-grep wlasciwosci Rejection<T> (baza ImportRejection): {prop_names(p)}; ImportRejection wlasnych: "
          f"{len([r for r in p if r['file'].endswith('ImportRejection.cs')])}")
    gpr = grep(r"^\s*public\s+\S+\s+\w+\s*\{\s*get;", [CORE + "/DecisionEngine/Rejection.cs", CORE + "/MediaFiles/EpisodeImport/ImportRejection.cs"])
    compare(p, gpr)
    mr = sg({"kind": "property_declaration", "has": {"field": "type", "regex": "^ImportRejectionReason$"}},
            [API5 + "/ManualImport/ManualImportResource.cs"], name="r31_api")
    show("ast-grep v5 ManualImportResource: wlasciwosc typu ImportRejectionReason", mr)
    nd = sg({"kind": "object_creation_expression", "has": {"field": "type", "regex": "^ImportDecision$"},
             "regex": r"^new ImportDecision\(\s*localEpisode\s*\)$"}, [MIS], name="r31_nd")
    show("ast-grep new ImportDecision(localEpisode) bez odrzucen w MIS", nd)
    ex = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^Execute$"}}, [MIS], name="r31_ex")
    show("  metoda Execute (zakres)", ex, span=True)
    inv = sg({"kind": "member_access_expression", "regex": r"^ImportRejectionReason\.InvalidSeasonOrEpisode$"}, [SRC],
             scope="nontest", name="r31_inv")
    show("ast-grep ImportRejectionReason.InvalidSeasonOrEpisode", inv)
    for r in inv:
        pm = sg(inside_method({"kind": "member_access_expression", "regex": r"^ImportRejectionReason\.InvalidSeasonOrEpisode$"},
                              "^GetDecision$"), [r["file"]], name="r31_pm")
        print(f"      w GetDecision: {bool(pm)}")
    gd = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^GetDecision$"}}, [IDM], name="r31_gd")
    show("  GetDecision w ImportDecisionMaker (zakresy)", gd, span=True)
    sc = sg(call({"kind": "member_access_expression", "all": [{"has": {"field": "name", "regex": "^(GetImportDecisions|GetDecision)$"}},
                                                               {"has": {"field": "expression", "regex": "^_importDecisionMaker$"}}]}),
            [MIS], name="r31_sc")
    show("ast-grep _importDecisionMaker.GetImportDecisions/GetDecision w MIS", sc)


@check("R32")
def r32():
    print("R32 K2: SeasonNumbersFormatter.Format 4 wywolania produkcyjne; formatSeasonNumbers (TS) 3; .Last() :17; lokalizacja w Discord/Slack tylko przy walidacji (:647, :229); NotificationService bez ILocalizationService; en.json:2213,2215,2229; fixture 8 przypadkow")
    a = sg(call({"kind": "member_access_expression", "all": [{"has": {"field": "expression", "regex": "^SeasonNumbersFormatter$"}},
                                                              {"has": {"field": "name", "regex": "^Format$"}}]}),
           [SRC], scope="nontest", name="r32_cs")
    show("ast-grep SeasonNumbersFormatter.Format(...)", a)
    g = grep(r"SeasonNumbersFormatter\.Format\s*\(", [SRC], scope="nontest")
    compare(a, g)
    t = []
    for lang in ("tsx", "typescript"):
        t += [r for r in sg({"kind": "call_expression", "has": {"field": "function", "regex": "^formatSeasonNumbers$"}}, [FE],
                            lang=lang, name="r32_ts_" + lang) if r["file"].endswith(".tsx" if lang == "tsx" else ".ts")]
    show("ast-grep formatSeasonNumbers(...)", t)
    gt = grep(r"\bformatSeasonNumbers\s*\(", [FE], include=("*.ts", "*.tsx"))
    gt = [r for r in gt if "function formatSeasonNumbers" not in r["text"]]
    compare(t, gt)
    last = sg(call_named("^Last$"), [CORE + "/Parser/SeasonNumbersFormatter.cs"], name="r32_last")
    show("ast-grep .Last() w formaterze", last)
    loc = sg(call({"kind": "member_access_expression", "all": [{"has": {"field": "expression", "regex": "^_localizationService$"}},
                                                                {"has": {"field": "name", "regex": "^GetLocalizedString$"}}]}),
             [CORE + "/Notifications/Discord/Discord.cs", CORE + "/Notifications/Slack/Slack.cs"], name="r32_loc")
    show("ast-grep _localizationService.GetLocalizedString w Discord/Slack", loc)
    for r in loc:
        mth = sg(inside_method({"kind": "invocation_expression", "regex": r"GetLocalizedString"}, r"^Test\w*$"), [r["file"]],
                 name="r32_tm")
        print(f"      {short(r['file'])}:{r['line']} w metodzie Test*: {any(x['line'] == r['line'] for x in mth)}")
    z = sg(ident("^(ILocalizationService|_localizationService)$"), [CORE + "/Notifications/NotificationService.cs"], name="r32_z")
    zero(z, grep(r"LocalizationService", [CORE + "/Notifications/NotificationService.cs"]), "ILocalizationService w NotificationService")
    k = sg({"kind": "pair", "has": {"field": "key", "regex": '^"(SeasonNumberToken|SeasonRangeToken|SeasonListToken)"$'}},
           [CORE + "/Localization/Core/en.json"], lang="json", name="r32_en")
    show("ast-grep (json) klucze Season*Token w backendowym en.json", k)
    tc = sg({"kind": "attribute", "has": {"field": "name", "regex": "^TestCase$"}},
            [CORE_TEST + "/ParserTests/SeasonNumbersFormatterFixture.cs"], name="r32_tc")
    print(f"   ast-grep [TestCase] w SeasonNumbersFormatterFixture: {len(tc)}; puste wejscie: "
          f"{any(re.search(r'new\s*(int)?\[\]\s*\{\s*\}', r['full']) for r in tc)}")


@check("R33")
def r33():
    print("R33 K3: krawedzie Parser.Model -> Parser: ParsedEpisodeInfo.cs:128 (SeasonNumbersFormatter), LocalEpisode.cs:57,62 (InvalidSeasonException); wyjatek lapie tylko NotSampleSpecification.cs:41")
    a = sg(ident("^(SeasonNumbersFormatter|InvalidSeasonException)$"), [CORE + "/Parser/Model"], name="r33_e")
    show("ast-grep typy z Parser/*.cs uzyte w Parser/Model", a)
    c = sg({"kind": "catch_clause", "has": {"kind": "catch_declaration", "regex": r"InvalidSeasonException"}}, [SRC],
           scope="nontest", name="r33_c")
    show("ast-grep catch (InvalidSeasonException)", c)
    g = grep(r"catch\s*\(\s*InvalidSeasonException", [SRC], scope="nontest")
    compare([dict(r, text="") for r in c], [dict(r, text="") for r in g])
    u = sg({"kind": "using_directive", "not": {"regex": r"^using\s+(System|NzbDrone\.Core\.Parser)"}},
           [CORE + "/Parser/Model/LocalEpisode.cs", CORE + "/Parser/Model/RemoteEpisode.cs", CORE + "/Parser/Model/ReleaseInfo.cs"],
           name="r33_u")
    show("ast-grep using spoza System i Parser w LocalEpisode/RemoteEpisode/ReleaseInfo", u)


@check("R34")
def r34():
    print("R34 K5: v3 ReleaseResource i v3 ParsedEpisodeInfoResource kopiuja te same 14 pol; FirstOrDefault(-1) w 2 kopiach; v3 ParsedEpisodeInfoResource uzywa tylko v3 ParseResource.cs:13; ToModel :169-204; v5 ReleaseResource sklada podzasoby :13-16")
    rel = API3 + "/Indexers/ReleaseResource.cs"
    pei = API3 + "/Parse/ParsedEpisodeInfoResource.cs"

    def copied(path, var, name):
        res = sg(inside_method({"kind": "assignment_expression",
                                "has": {"field": "right", "regex": rf"^{var}\.\w+"}}, "^ToResource$"), [path], name=name)
        return {re.match(r"(\w+)", r["full"]).group(1): r["line"] for r in res}

    a = copied(rel, "parsedEpisodeInfo", "r34_rel")
    b = copied(pei, "model", "r34_pei")
    common = [k for k in a if k in b]
    print(f"   ast-grep pola z ParsedEpisodeInfo: ReleaseResource {len(a)}, ParsedEpisodeInfoResource {len(b)}, wspolne {len(common)}")
    print(f"      wspolne: {', '.join(common)}")
    print(f"      tylko ReleaseResource: {[k for k in a if k not in b]}")
    ga = grep(r"^\s*\w+\s*=\s*parsedEpisodeInfo\.", [rel])
    gb = grep(r"^\s*\w+\s*=\s*model\.", [pei])
    print(f"   grep: ReleaseResource {len(ga)}, ParsedEpisodeInfoResource {len(gb)}")
    f = sg(call({"kind": "member_access_expression", "has": {"field": "name", "regex": "^FirstOrDefault$"},
                 "regex": r"SeasonNumbers\.FirstOrDefault$"}), [API3], name="r34_fod")
    f = [r for r in f if "(-1)" in r["full"]]
    show("ast-grep SeasonNumbers.FirstOrDefault(-1) w v3", f)
    gf = grep(r"SeasonNumbers\.FirstOrDefault\(-1\)", [API3])
    compare(f, gf)
    u = sg({"kind": "identifier", "regex": "^ParsedEpisodeInfoResource$",
            "not": {"inside": {"kind": "class_declaration", "has": {"field": "name", "regex": "^ParsedEpisodeInfoResource(Mapper)?$"},
                               "stopBy": "end"}}}, [API3], name="r34_use")
    show("ast-grep uzycia typu v3 ParsedEpisodeInfoResource poza wlasnym plikiem", u)
    tm = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^ToModel$"}}, [rel], name="r34_tm")
    show("ast-grep ToModel (zakres)", tm, span=True)
    v5 = sg(inside_class({"kind": "property_declaration", "has": {"field": "type", "regex": r"Resource\??$"}}, "^ReleaseResource$"),
            [API5 + "/Release/ReleaseResource.cs"], name="r34_v5")
    show("ast-grep v5 ReleaseResource: wlasciwosci-podzasoby", v5)


@check("R35")
def r35():
    print("R35 K5: frontend nie wola v3 poza akcjami dostawcow (useProviderOptions.ts:77)")
    a = []
    for lang in ("tsx", "typescript"):
        a += [r for r in sg({"any": [{"kind": "string", "regex": r"v3"}, {"kind": "template_string", "regex": r"v3"}]}, [FE],
                            lang=lang, name="r35_" + lang) if r["file"].endswith(".tsx" if lang == "tsx" else ".ts")]
    show("ast-grep napisy z 'v3' we frontendzie", a)
    g = grep(r"v3", [FE], include=("*.ts", "*.tsx"))
    show("grep", g, limit=0)
    compare(a, g)


@check("R36")
def r36():
    print("R36 K10: ReprocessItem (MIS:157-204): agregacja, przywrocenie wartosci, publiczne GetDecision, filtr :201")
    m = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^ReprocessItem$"}}, [MIS], name="r36_m")
    show("ast-grep ReprocessItem (zakres)", m, span=True)
    steps = sg(inside_method({"any": [
        call({"kind": "member_access_expression", "has": {"field": "name", "regex": "^(Augment|GetDecision|UpdateEpisodeCustomFormats)$"}}),
        {"kind": "invocation_expression", "regex": r"\.Where\(r => r\.Reason != ImportRejectionReason\.MultiSeason\)"}]},
        "^ReprocessItem$"), [MIS], name="r36_s")
    show("ast-grep kroki w ReprocessItem", steps)
    g = grep(r"_aggregationService\.Augment|_importDecisionMaker\.GetDecision|ImportRejectionReason\.MultiSeason", [MIS])
    compare([r for r in steps if "UpdateEpisodeCustomFormats" not in r["full"]], g)


@check("R37")
def r37():
    print("R37 K1: SelectEpisodeModal ma 3 wywolujacych; oba z importu recznego podaja liste jednoelementowa "
          "(InteractiveImportModalContent.tsx:1019-1022, InteractiveImportRow.tsx:584), trzeci to OverrideMatch (:359); "
          "v5 QueueResource ma IsFullSeason (:91), GroupBy sezonow :57-59")
    el = sg({"any": [{"kind": "jsx_self_closing_element", "has": {"field": "name", "regex": "^SelectEpisodeModal$"}},
                     {"kind": "jsx_opening_element", "has": {"field": "name", "regex": "^SelectEpisodeModal$"}}]},
            [FE], lang="tsx", name="r37_el")
    show("ast-grep <SelectEpisodeModal ...> (wywolujacy)", el, span=True)
    g = grep(r"<SelectEpisodeModal\b", [FE], include=("*.tsx",))
    compare(el, g)
    at = sg({"kind": "jsx_attribute", "regex": r"^seasonNumbers=",
             "inside": {"any": [{"kind": "jsx_self_closing_element", "has": {"field": "name", "regex": "^SelectEpisodeModal$"}},
                                {"kind": "jsx_opening_element", "has": {"field": "name", "regex": "^SelectEpisodeModal$"}}]}},
            [FE], lang="tsx", name="r37_at")
    show("  atrybut seasonNumbers", at, span=True)
    q = API5 + "/Queue/QueueResource.cs"
    p = sg({"kind": "property_declaration", "has": {"field": "name", "regex": "^IsFullSeason$"}}, [q], name="r37_p")
    show("ast-grep deklaracja IsFullSeason", p)
    a = sg({"kind": "assignment_expression", "has": {"field": "left", "regex": "^IsFullSeason$"}}, [q], name="r37_a")
    show("ast-grep przypisanie IsFullSeason w mapperze", a)
    gb = sg(call_named("^GroupBy$"), [q], name="r37_g")
    show("ast-grep GroupBy w QueueResource", gb)


@check("R38")
def r38():
    print("R38 K8: 'galaz :77 tez jest bez testu' (sekcja 5, K8) - czy testy przechodza przez HasOwnSeason :77")
    m = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^HasOwnSeason$"}}, [MSPS], name="r38_m")
    show("ast-grep HasOwnSeason (zakres)", m, span=True)
    ret = sg(inside_method({"kind": "return_statement", "regex": r"SeasonNumbers\.Any\(\)\s*&&\s*!fileEpisodeInfo\.IsMiniSeries"},
                           "^HasOwnSeason$"), [MSPS], name="r38_ret")
    show("ast-grep return ... SeasonNumbers.Any() && !IsMiniSeries", ret)
    # Parser: mini-series = brak sezonu, brak numeracji absolutnej, sa numery odcinkow -> SeasonNumbers=[1], IsMiniSeries=true
    ms = sg({"kind": "assignment_expression", "regex": r"^result\.(IsMiniSeries\s*=\s*true|SeasonNumbers\s*=\s*\[1\])$",
             "inside": {"kind": "if_statement", "stopBy": "end",
                        "has": {"field": "condition", "regex": r"!result\.AbsoluteEpisodeNumbers\.Any\(\)\s*&&\s*result\.EpisodeNumbers\.Any\(\)"}}},
            [PARSER], name="r38_parser")
    show("ast-grep Parser: galaz mini-series", ms)
    gms = grep(r"result\.(IsMiniSeries\s*=\s*true|SeasonNumbers\s*=\s*\[1\])", [PARSER])
    compare(ms, gms)
    # testy, ktore podaja plik bez sezonu (Series.Title.E05...) i oczekuja odrzucenia
    t = sg(dict(TEST_METHOD, has={"kind": "block", "stopBy": "end", "has": {
        "kind": "invocation_expression", "stopBy": "end", "regex": r'^GivenFileName\("[^"]*\.E\d+'}}), [MSPS_FX], name="r38_t")
    for r in t:
        n = re.search(r"void\s+(\w+)", r["full"]).group(1)
        rej = "BeFalse" in r["full"]
        mini = "IsMiniSeries.Should().BeTrue()" in r["full"]
        print(f"   ast-grep test {short(r['file'])}:{r['line']}-{r['end']} {n}: oczekuje odrzucenia={rej}, asercja IsMiniSeries={mini}")
    gt = grep(r'GivenFileName\("[^"]*\.E[0-9]+', [MSPS_FX])
    show("grep GivenFileName(\"...E05...\")", gt)
    acc = sg(dict(TEST_METHOD, has={"kind": "block", "stopBy": "end", "regex": r"Accepted\.Should\(\)\.BeTrue\(\)"},
                  regex=r"should_accept_if_file_has_season_number"), [MSPS_FX], name="r38_acc")
    show("ast-grep test wyniku true na :77 (plik S02E05 z setupu)", acc, span=True)


def main(argv):
    want = [a.upper() for a in argv] or list(CHECKS)
    head = subprocess.run(["git", "rev-parse", "--short=10", "HEAD"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    ver = subprocess.run([SG, "--version"], capture_output=True, text=True).stdout.strip()
    gver = subprocess.run([GREP, "--version"], capture_output=True, text=True).stdout.splitlines()[0]
    print(f"# m4l4-3 ast-grep verification output (refactor-opportunities/research.md, R0-R38)")
    print(f"# HEAD {head}, {ver}, {gver}")
    for cid in want:
        print("=" * 100)
        CHECKS[cid]()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main(sys.argv[1:])
