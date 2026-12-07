"""m4l3-2: weryfikacja twierdzen strukturalnych research.md ast-grepem + grep.

Runda 1: C1-C37. Runda 2: C38-C77 (twierdzenia pominiete w rundzie 1) i C78 (pliki, ktorych tree-sitter
nie parsuje: tam reguly ast-grep moga po cichu nic nie znalezc, rozstrzyga grep).
Uruchomienie z dowolnego katalogu: python -I verify.py [C1 C2 ...]  (bez argumentow: wszystkie)
Dla kazdej kontroli: regula ast-grep (YAML zapisany jako JSON), wynik (plik:linia),
niezalezny grep (regex tekstowy po liniach) i roznice miedzy nimi.

Wymaga ast-grep >= 0.51 i GNU grep. Sciezki mozna nadpisac zmiennymi AST_GREP i GREP.
Na Windows: GNU grep z Git for Windows (MSYS). Wzorzec idzie przez plik (-f), bo MSYS
globbuje argumenty z ?, *, [ uruchomione z procesu natywnego i zjada ukosniki wsteczne.
Binarke ast-grep wolamy wprost (nie przez shim .cmd), zeby cmd.exe nie dotykal argumentow.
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
RULES = os.path.join(tempfile.gettempdir(), "m4l3-sgverify-rules")
os.makedirs(RULES, exist_ok=True)

SRC = "src"
CORE = "src/NzbDrone.Core"
CORE_TEST = "src/NzbDrone.Core.Test"
FE = "frontend/src"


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


def sg(rule, paths, lang="csharp", scope="all", name="r"):
    doc = {"id": name, "language": lang, "severity": "info", "rule": rule}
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
                    "text": m["text"].strip().splitlines()[0][:110]})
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
            out.append({"file": f, "line": int(mm.group(2)), "text": mm.group(3).strip()[:110]})
    out.sort(key=lambda x: (x["file"], x["line"]))
    return out


def lines(res):
    return OrderedDict(((r["file"], r["line"]), r["text"]) for r in res)


def short(f):
    return f.replace("src/NzbDrone.Core.Test/", "Core.Test/").replace("src/NzbDrone.Core/", "Core/") \
        .replace("src/Sonarr.Api.", "Api.").replace("frontend/src/", "fe/")


def show(title, res, limit=80):
    ls = lines(res)
    files = Counter(f for f, _ in ls)
    print(f"   {title}: {len(res)} dopasowan, {len(ls)} linii, {len(files)} plikow")
    for (f, l), t in list(ls.items())[:limit]:
        print(f"      {short(f)}:{l}  {t}")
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


def ident(name_regex):
    return {"kind": "identifier", "regex": name_regex}


def member(name_regex, expr_regex=None, kind="member_access_expression"):
    alls = [{"has": {"field": "name", "regex": name_regex}}]
    if expr_regex:
        alls.append({"has": {"field": "expression", "regex": expr_regex}})
    return {"kind": kind, "all": alls}


def call(fn_rule):
    return {"kind": "invocation_expression", "has": dict(field="function", **fn_rule)}


def inside_method(rule, method_regex):
    r = dict(rule)
    r["inside"] = {"kind": "method_declaration", "has": {"field": "name", "regex": method_regex},
                   "stopBy": "end"}
    return r


SEASON_TYPE_FILES = re.compile(r"(SeasonType(Resource)?\.cs|SkyHookProxy\.cs)$")
DECL_KINDS = [{"kind": k} for k in ("class_declaration", "enum_declaration", "interface_declaration",
                                    "struct_declaration", "record_declaration")]

CHECKS = OrderedDict()


def check(cid):
    def deco(fn):
        CHECKS[cid] = fn
        return fn
    return deco


@check("C1")
def c1():
    print("C1  IsMultiSeason: 12 linii nie-testowych = 2 definicje + 3 w DTO migracji 161 + 7 odczytow")
    a = sg(ident("^IsMultiSeason$"), [SRC], scope="nontest", name="c1_ident")
    show("ast-grep identyfikatory", a)
    show("  w tym definicje wlasciwosci",
         sg({"kind": "property_declaration", "has": {"field": "name", "regex": "^IsMultiSeason$"}},
            [SRC], scope="nontest", name="c1_def"))
    show("  w tym dostep a.b i a?.b",
         sg({"any": [member("^IsMultiSeason$"), {"kind": "member_binding_expression",
                                                 "has": {"field": "name", "regex": "^IsMultiSeason$"}}]},
            [SRC], scope="nontest", name="c1_access"))
    g = grep(r"\bIsMultiSeason\b", [SRC], scope="nontest")
    show("grep -w", g, limit=0)
    compare(a, g)


@check("C2")
def c2():
    print("C2  SeasonNumbers: 58 linii / 20 plikow; 9 linii / 5 plikow SeasonType; reszta 49 / 15")
    a = sg(ident("^SeasonNumbers$"), [SRC], scope="nontest", name="c2_ident")
    ls = show("ast-grep identyfikatory", a, limit=0)
    st = [k for k in ls if SEASON_TYPE_FILES.search(k[0])]
    rest = [k for k in ls if not SEASON_TYPE_FILES.search(k[0])]
    print(f"   SeasonType/SkyHook: {len(st)} linii w {len(set(f for f, _ in st))} plikach; "
          f"reszta: {len(rest)} linii w {len(set(f for f, _ in rest))} plikach")
    for f, n in sorted(Counter(f for f, _ in rest).items()):
        print(f"      {short(f)}: {n}")
    g = grep(r"\bSeasonNumbers\b", [SRC], scope="nontest")
    show("grep -w", g, limit=0)
    compare(a, g)


@check("C3")
def c3():
    print("C3  21 linii bierze tylko pierwszy sezon (SeasonNumbers.First/FirstOrDefault)")
    rule = {"any": [
        call(dict(kind="member_access_expression", all=[
            {"has": {"field": "name", "regex": "^(First|FirstOrDefault|Single|SingleOrDefault|Min|ElementAt)$"}},
            {"has": {"field": "expression", "regex": "SeasonNumbers$"}}])),
        {"kind": "element_access_expression", "regex": r"SeasonNumbers\s*\["},
    ]}
    a = sg(rule, [SRC], scope="nontest", name="c3")
    show("ast-grep", a)
    g = grep(r"SeasonNumbers\??\.(First|FirstOrDefault|Single|SingleOrDefault|Min|ElementAt)\(|SeasonNumbers\[",
             [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    print("   kontrola wywolan wieloliniowych (.SeasonNumbers na koncu linii):")
    show("grep", grep(r"SeasonNumbers\s*$", [SRC], scope="nontest"))


@check("C4")
def c4():
    print("C4  ReleaseType.MultiSeasonPack: jedyny producent ParsedEpisodeInfo.cs:111")
    a = sg(member("^MultiSeasonPack$"), [SRC], scope="nontest", name="c4")
    show("ast-grep", a)
    g = grep(r"\.MultiSeasonPack\b", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C5")
def c5():
    print("C5/C6  RejectionReason.MultiSeason: Import 3 uzycia (MSPS:41,53, ManualImport:201); Download 1 (MSS:23)")
    a = sg(member("^MultiSeason$", "(ImportRejectionReason|DownloadRejectionReason)$"), [SRC], scope="nontest",
           name="c5")
    show("ast-grep", a)
    g = grep(r"RejectionReason\.MultiSeason\b", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)
    show("ast-grep porownania ==/!= z MultiSeason",
         sg({"kind": "binary_expression", "regex": r"RejectionReason\.MultiSeason\b"}, [SRC], scope="nontest",
            name="c5b"))


@check("C7")
def c7():
    print("C7  Pending Add/AddMany: 3 wywolania, wszystkie w ProcessDecisions (po GetQualifiedReports)")
    base = call(dict(kind="member_access_expression", all=[
        {"has": {"field": "name", "regex": "^(Add|AddMany)$"}},
        {"has": {"field": "expression", "regex": "(?i)pending"}}]))
    a = sg(base, [SRC], scope="nontest", name="c7")
    show("ast-grep (dowolny *pending*.Add/AddMany)", a)
    show("  w tym wewnatrz ProcessDecisions", sg(inside_method(base, "^ProcessDecisions$"), [SRC],
                                                  scope="nontest", name="c7b"))
    g = grep(r"[Pp]ending\w*\.(Add|AddMany)\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C8")
def c8():
    print("C8  DownloadRelease (V3, V5) nie czyta Rejections/Rejected/Approved")
    files = ["src/Sonarr.Api.V5/Release/ReleaseController.cs", "src/Sonarr.Api.V3/Indexers/ReleaseController.cs"]
    meth = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^DownloadRelease$"}}, files,
              name="c8m")
    for m in meth:
        print(f"   metoda DownloadRelease: {short(m['file'])}:{m['line']}-{m['end']}")
    a = sg(inside_method(ident("^(Rejections|Rejected|Approved|TemporarilyRejected|DownloadAllowed)$"),
                         "^DownloadRelease$"), files, name="c8")
    show("ast-grep identyfikatory w DownloadRelease", a)
    g = grep(r"\b(Rejections|Rejected|Approved|TemporarilyRejected|DownloadAllowed)\b", files)
    rng = {m["file"]: (m["line"], m["end"]) for m in meth}
    g_in = [r for r in g if rng.get(r["file"]) and rng[r["file"]][0] <= r["line"] <= rng[r["file"]][1]]
    show("grep w tych samych zakresach linii", g_in)
    show("grep w calych plikach (kontekst)", g)
    compare(a, g_in)


@check("C9")
def c9():
    print("C9  implementacje: IImportDecisionEngineSpecification 15, IDownloadDecisionEngineSpecification 38")
    for iface in ("IImportDecisionEngineSpecification", "IDownloadDecisionEngineSpecification"):
        a = sg({"kind": "class_declaration",
                "has": {"kind": "base_list", "has": {"regex": f"^{iface}$", "stopBy": "end"}}},
               [SRC], scope="nontest", name="c9_" + iface)
        show(f"ast-grep klasy z {iface} w base_list", a, limit=0)
        g = grep(rf"class\s+\w+.*:.*\b{iface}\b", [SRC], scope="nontest")
        show("grep", g, limit=0)
        compare(a, g)


@check("C10")
def c10():
    print("C10 MultiSeasonImportFixture: 14 x Mocker.Resolve<>, 6 specyfikacji, 3 agregatory; Subject = 15. klasa")
    f = ["src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/MultiSeasonImportFixture.cs"]
    a = sg(call(dict(kind="member_access_expression", all=[
        {"has": {"field": "expression", "regex": "^Mocker$"}},
        {"has": {"field": "name", "kind": "generic_name", "regex": "^Resolve<"}}])), f, name="c10")
    ls = show("ast-grep", a)
    names = [re.search(r"Resolve<(\w+)>", t).group(1) for t in ls.values()]
    print("   specyfikacje:", [n for n in names if n.endswith("Specification")])
    print("   agregatory:", [n for n in names if n.startswith("Aggregate")])
    show("  klasa bazowa fixture",
         sg({"kind": "class_declaration", "has": {"field": "name", "regex": "^MultiSeasonImportFixture$"}}, f,
            name="c10b"))
    g = grep(r"Mocker\.Resolve<", f)
    show("grep", g, limit=0)
    compare(a, g)


@check("C11")
def c11():
    print("C11 SeasonNumbersFormatter.Format: 4 miejsca (PEI:128, NotificationService:81, Discord:735, Slack:291)")
    a = sg(call(member("^Format$", "SeasonNumbersFormatter$")), [SRC], scope="nontest", name="c11")
    show("ast-grep", a)
    g = grep(r"SeasonNumbersFormatter\.Format\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C12")
def c12():
    print("C12 statyczny parser: MSPS:90,98; migracje 237:43, 203:41, 204:36,41 (lista pozytywna)")
    rule = call({"regex": r"^(NzbDrone\.Core\.)?(Parser\.)?(Parser|QualityParser|LanguageParser|ReleaseGroupParser"
                          r"|SceneChecker)\.[A-Za-z]+$"})
    paths = ["src/NzbDrone.Core/Datastore/Migration",
             "src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/MultiSeasonPackSpecification.cs"]
    a = sg(rule, paths, name="c12")
    show("ast-grep", a)
    g = grep(r"\b(Parser|QualityParser|LanguageParser|ReleaseGroupParser|SceneChecker)\.[A-Z]\w*\(", paths)
    show("grep", g, limit=0)
    compare(a, g)


@check("C13")
def c13():
    print("C13 frontend: 5 miejsc liczy wielosezonowosc po swojemu (useReleases:264, QueueRow:244, "
          "SelectEpisodeModalContent:67,102, ReleaseSceneIndicator:38)")
    rule = {"kind": "binary_expression",
            "regex": r"(?i)season\w*(\?)?\.length\s*(\?\?\s*0\s*\))?\s*(>|>=)\s*[12]\b"}
    a = sg(rule, [FE], lang="tsx", name="c13_tsx") + sg(rule, [FE], lang="typescript", name="c13_ts")
    show("ast-grep (tsx + typescript): seasons.length > 1 i warianty", a)
    g = grep(r"(season|Season)\w*\??\.length\s*(\?\?\s*0\s*\))?\s*(>|>=)\s*[12]\b", [FE],
             include=("*.ts", "*.tsx"))
    show("grep", g, limit=0)
    compare(a, g)


@check("C14")
def c14():
    print("C14 frontend: 0 testow (describe/it/test/expect)")
    rule = {"kind": "call_expression", "has": {"field": "function", "regex": "^(describe|it|test|expect)$"}}
    a = sg(rule, [FE], lang="tsx", name="c14_tsx") + sg(rule, [FE], lang="typescript", name="c14_ts")
    show("ast-grep", a)
    g = grep(r"(^|[^A-Za-z0-9_.])(describe|it|test|expect)\(", [FE], include=("*.ts", "*.tsx", "*.js", "*.jsx"))
    show("grep", g)
    compare(a, g)


def zero(cid, claim, rule, paths, gpattern, scope="all", include=("*.cs",)):
    print(f"{cid} {claim}")
    a = sg(rule, paths, scope=scope, name=cid.lower())
    show("ast-grep", a)
    g = grep(gpattern, paths, scope=scope, include=include)
    show("grep", g)
    compare(a, g)


@check("C15")
def c15():
    T = [d for d in (f"src/{x}" for x in os.listdir(os.path.join(ROOT, "src"))) if "Test" in d]
    zero("C15a", "ParseSeasonFolder w projektach testowych: 0", ident("^ParseSeasonFolder$"), T,
         r"\bParseSeasonFolder\b")
    zero("C15b", "SceneOrigin w GetEpisodesFixture: 0", ident("^SceneOrigin$"),
         ["src/NzbDrone.Core.Test/ParserTests/ParsingServiceTests/GetEpisodesFixture.cs"], r"\bSceneOrigin\b")
    zero("C15c", "InteractiveSearch/SkipRedownload w RedownloadFailedDownloadServiceFixture: 0",
         ident("^(InteractiveSearch|SkipRedownload|AutoRedownloadFailedFromInteractiveSearch)$"),
         ["src/NzbDrone.Core.Test/Download/RedownloadFailedDownloadServiceFixture.cs"],
         r"\b(InteractiveSearch|SkipRedownload|AutoRedownloadFailedFromInteractiveSearch)\b")
    zero("C15d", "ReleaseResource w projektach testowych API: 0", ident("^ReleaseResource$"),
         ["src/NzbDrone.Api.Test", "src/Sonarr.Http.Test"], r"\bReleaseResource\b")
    zero("C15e", "UntrackedDownloadCompletedEvent w NzbDrone.Core.Test: 0",
         ident("^UntrackedDownloadCompletedEvent$"), [CORE_TEST], r"\bUntrackedDownloadCompletedEvent\b")
    zero("C15f", "Discord/Slack w NzbDrone.Core.Test: 0 plikow", ident(r"^(Discord|Slack)\w*$"), [CORE_TEST],
         r"\b(Discord|Slack)\w*")
    ms_rule = {"any": [
        {"kind": "assignment_expression", "all": [{"has": {"field": "left", "regex": "^SeasonNumbers$"}},
                                                  {"has": {"field": "right", "regex": ","}}]},
        {"any": [{"kind": k} for k in ("string_literal", "verbatim_string_literal", "interpolated_string_expression",
                                       "raw_string_literal")],
         "regex": r"(?i)(S\d{1,2}\s*[-. ]\s*S\d{1,2}\b|S\d{1,2}-\d{1,2}\b|seasons?[ ._]\d{1,2}\s*-\s*\d{1,2})"}]}
    ms_grep = (r"SeasonNumbers = (\[|new List<int> ?\{) *[0-9]+ *,|[Ss][0-9]{1,2} *[-. ] *[Ss][0-9]{1,2}\b"
               r"|[Ss][0-9]{1,2}-[0-9]{1,2}\b|[Ss]easons?[ ._][0-9]{1,2} *- *[0-9]{1,2}")
    zero("C15g", "wejscia wielosezonowe w TrackedDownloadServiceFixture, MatchesFolderSpecificationFixture, "
                 "Download/Pending: 0", ms_rule,
         ["src/NzbDrone.Core.Test/Download/TrackedDownloads/TrackedDownloadServiceFixture.cs",
          "src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/Specifications/MatchesFolderSpecificationFixture.cs",
          "src/NzbDrone.Core.Test/Download/Pending"], ms_grep)
    zero("C15i", "AnimeSeasonSearchCriteria w fixture BTN i HDBits: 0", ident("^AnimeSeasonSearchCriteria$"),
         ["src/NzbDrone.Core.Test/IndexerTests/BroadcastheNetTests", "src/NzbDrone.Core.Test/IndexerTests/HDBitsTests"],
         r"\bAnimeSeasonSearchCriteria\b")
    zero("C15j", "Episodes = null w QueueResourceFixture: 0",
         {"kind": "assignment_expression", "all": [{"has": {"field": "left", "regex": "^Episodes$"}},
                                                   {"has": {"field": "right", "kind": "null_literal"}}]},
         ["src/NzbDrone.Api.Test/v5/Queue/QueueResourceFixture.cs"], r"Episodes\s*=\s*null")
    zero("C15k", "puste SeasonNumbers w DecisionEngineTests/Search: 0",
         {"kind": "assignment_expression", "all": [
             {"has": {"field": "left", "regex": "^SeasonNumbers$"}},
             {"has": {"field": "right", "regex": r"^(\[\s*\]|new List<int>\s*\(\s*\)|new List<int>\s*\{\s*\})$"}}]},
         ["src/NzbDrone.Core.Test/DecisionEngineTests/Search"],
         r"SeasonNumbers\s*=\s*(\[\s*\]|new List<int>\s*(\(\s*\)|\{\s*\}))")
    print("C15k2 ParsedEpisodeInfo tworzone BEZ SeasonNumbers w DecisionEngineTests/Search (domyslnie [] -> fallback)")
    show("ast-grep", sg({"kind": "object_creation_expression",
                         "has": {"field": "type", "regex": "^ParsedEpisodeInfo$"},
                         "not": {"has": {"field": "initializer", "has": {
                             "kind": "assignment_expression", "has": {"field": "left", "regex": "^SeasonNumbers$"}}}}},
                        ["src/NzbDrone.Core.Test/DecisionEngineTests/Search"], name="c15k2"))


@check("C16")
def c16():
    print("C16 SeasonNumbers w testach: 116 linii / 25 plikow; GetEpisodes 26, TrackedDownload 16, MatchesFolder 11")
    a = sg(ident("^SeasonNumbers$"), [SRC], scope="test", name="c16")
    ls = show("ast-grep", a, limit=0)
    for f, n in Counter(f for f, _ in ls).most_common(6):
        print(f"      {short(f)}: {n}")
    g = grep(r"\bSeasonNumbers\b", [SRC], scope="test")
    show("grep", g, limit=0)
    compare(a, g)


@check("C17")
def c17():
    print("C17 MultiSeasonPackSpecification / MultiSeasonSpecification: 0 zaleznych poza DI")
    a = sg(ident("^(MultiSeasonPackSpecification|MultiSeasonSpecification)$"), [SRC], scope="nontest", name="c17")
    show("ast-grep", a)
    g = grep(r"\b(MultiSeasonPackSpecification|MultiSeasonSpecification)\b", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C18")
def c18():
    print("C18 Parser.Model -> Parser: 2 krawedzie (SeasonNumbersFormatter w PEI:128, InvalidSeasonException w "
          "LocalEpisode:57,62)")
    top = sorted(f"src/NzbDrone.Core/Parser/{x}" for x in os.listdir(os.path.join(ROOT, CORE, "Parser"))
                 if x.endswith(".cs"))
    decl = sg({"kind": "identifier", "inside": {"any": DECL_KINDS, "field": "name"}}, top, name="c18decl")
    names = sorted(set(d["text"] for d in decl))
    print(f"   typy zadeklarowane w Parser/*.cs ({len(top)} plikow): {names}")
    ns = grep(r"^namespace ", top)
    print("   przestrzenie nazw:", sorted(set(r["text"] for r in ns)))
    model = ["src/NzbDrone.Core/Parser/Model"]
    alt = "|".join(names)
    a = sg(ident(f"^({alt})$"), model, name="c18")
    show("ast-grep identyfikatory typow Parser w Parser/Model", a)
    g = grep(rf"\b({alt})\b", model)
    show("grep", g)
    compare(a, g)


@check("C19")
def c19():
    print("C19 V5 Parse/ParseResource.cs:13 wystawia domenowy ParsedEpisodeInfo")
    paths = ["src/Sonarr.Api.V3", "src/Sonarr.Api.V5"]
    a = sg({"kind": "property_declaration", "has": {"field": "type", "regex": r"^ParsedEpisodeInfo\??$"}}, paths,
           name="c19")
    show("ast-grep", a)
    g = grep(r"public\s+ParsedEpisodeInfo\??\s+\w+\s*\{", paths)
    show("grep", g, limit=0)
    compare(a, g)


@check("C20")
def c20():
    print("C20 DownloadReport: grab interaktywny to jedyna sprawdzona sciezka wysylki paczki (I13/D4)")
    a = sg(call(member("^DownloadReport$")), [SRC], scope="nontest", name="c20")
    show("ast-grep", a)
    g = grep(r"\.DownloadReport\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C21")
def c21():
    print("C21 ImportDecisionMaker ocenia wszystkie specyfikacje (jedno wywolanie EvaluateSpec, Select po calej liscie)")
    f = ["src/NzbDrone.Core/MediaFiles/EpisodeImport/ImportDecisionMaker.cs"]
    show("ast-grep uzycia _specifications", sg(ident("^_specifications$"), f, name="c21a"))
    a = sg(call({"regex": "^EvaluateSpec$"}), f, name="c21b")
    show("ast-grep wywolania EvaluateSpec", a)
    show("ast-grep wywolania IsSatisfiedBy", sg(call(member("^IsSatisfiedBy$")), f, name="c21c"))
    g = grep(r"\bEvaluateSpec\b|_specifications", f)
    show("grep", g)


@check("C23")
def c23():
    print("C23 HistoryService zapisuje ReleaseType jako string (:180)")
    f = ["src/NzbDrone.Core/History"]
    a = sg(call(member("^ToString$", r"ReleaseType$")), f, name="c23")
    show("ast-grep", a)
    g = grep(r"ReleaseType\??\.ToString\(", f)
    show("grep", g, limit=0)
    compare(a, g)


@check("C29")
def c29():
    print("C29 SignalR kolejki: tylko ModelAction.Sync bez danych (V5 QueueController:426,432)")
    paths = ["src/Sonarr.Api.V5/Queue", "src/Sonarr.Api.V3/Queue"]
    a = sg(call({"regex": r"BroadcastResourceChange$"}), paths, name="c29")
    show("ast-grep", a)
    g = grep(r"BroadcastResourceChange\(", paths)
    show("grep", g, limit=0)
    compare(a, g)


@check("C32")
def c32():
    print("C32 SeasonParserFixture should_parse_multi_season_release: 14 przypadkow (:112-136)")
    f = ["src/NzbDrone.Core.Test/ParserTests/SeasonParserFixture.cs"]
    meth = sg({"kind": "method_declaration", "has": {"field": "name", "regex": "^should_parse_multi_season_release$"}},
              f, name="c32m")
    for m in meth:
        print(f"   metoda: {m['line']}-{m['end']}")
    a = sg({"kind": "attribute", "has": {"field": "name", "regex": "^TestCase$"},
            "inside": {"kind": "method_declaration",
                       "has": {"field": "name", "regex": "^should_parse_multi_season_release$"}, "stopBy": "end"}},
           f, name="c32")
    show("ast-grep atrybuty TestCase", a, limit=0)
    g = grep(r"\[TestCase\(", f)
    rng = (meth[0]["line"], meth[0]["end"]) if meth else (0, 0)
    g_in = [r for r in g if rng[0] <= r["line"] <= rng[1]]
    show("grep w zakresie metody", g_in, limit=0)
    compare(a, g_in)


@check("C36")
def c36():
    print("C36 GetFullSeasonMessage: wywolania w NotificationService (:67, :225, :269)")
    f = ["src/NzbDrone.Core/Notifications/NotificationService.cs"]
    a = sg(call({"regex": "^GetFullSeasonMessage$"}), f, name="c36")
    show("ast-grep", a)
    g = grep(r"\bGetFullSeasonMessage\(", f)
    show("grep (z deklaracja)", g)
    compare(a, g)


@check("C37")
def c37():
    print("C37 EpisodeUnexpected: jedyny producent MatchesFolderSpecification (:64-76)")
    a = sg(member("^EpisodeUnexpected$", "^ImportRejectionReason$"), [SRC], scope="nontest", name="c37")
    show("ast-grep", a)
    g = grep(r"ImportRejectionReason\.EpisodeUnexpected\b", [SRC], scope="nontest")
    show("grep", g)
    compare(a, g)


# =============================================================================================
# Runda 2: twierdzenia strukturalne, ktorych runda 1 (C1-C37) nie objela
# =============================================================================================
API = ["src/Sonarr.Api.V3", "src/Sonarr.Api.V5"]
FE_INC = ("*.ts", "*.tsx")
STRING_KINDS = [{"kind": k} for k in ("string_literal", "verbatim_string_literal", "interpolated_string_expression",
                                      "raw_string_literal")]
TS_NAME_KINDS = ("identifier", "property_identifier", "shorthand_property_identifier",
                 "shorthand_property_identifier_pattern")


def fe_sg(rule, paths, name):
    # .tsx parsuje jezyk tsx, .ts jezyk typescript: regula idzie przez oba
    return sg(rule, paths, lang="tsx", name=name + "_tsx") + sg(rule, paths, lang="typescript", name=name + "_ts")


def fe_name(regex):
    return {"any": [{"kind": k, "regex": regex} for k in TS_NAME_KINDS]}


def test_method_names(paths, name):
    # identyfikator nazwy metody z atrybutem [Test] albo [TestCase(...)]
    return sg({"kind": "identifier", "inside": {
        "kind": "method_declaration", "field": "name",
        "has": {"kind": "attribute", "has": {"field": "name", "regex": "^(Test|TestCase)$"}, "stopBy": "end"}}},
        paths, name=name)


def find_file(class_name, under=SRC):
    hits = grep(rf"class\s+{class_name}\b", [under])
    return sorted(set(h["file"] for h in hits))


@check("C38")
def c38():
    print("C38 SeasonNumbers w API: 3 rownolegle mapowania (V3 Parse/ParsedEpisodeInfoResource, V3 Indexers/ReleaseResource,"
          " V5 Release/ParsedEpisodeInfoResource)")
    a = sg(ident("^SeasonNumbers$"), API, name="c38")
    ls = show("ast-grep", a)
    print("   pliki poza SeasonType:", sorted(set(short(f) for f, _ in ls if not SEASON_TYPE_FILES.search(f))))
    g = grep(r"\bSeasonNumbers\b", API)
    show("grep", g, limit=0)
    compare(a, g)


@check("C39")
def c39():
    print("C39 V3 seasonNumber = pierwszy sezon albo -1 w dwoch kopiach (ParsedEpisodeInfoResource:57, ReleaseResource:124);"
          " V5: 0")
    rule = {"kind": "assignment_expression", "all": [
        {"has": {"field": "left", "regex": "^SeasonNumber$"}},
        {"has": {"field": "right", "regex": r"SeasonNumbers\.FirstOrDefault\(\s*-1\s*\)"}}]}
    a = sg(rule, API, name="c39")
    show("ast-grep", a)
    g = grep(r"\bSeasonNumber\s*=\s*.*SeasonNumbers\.FirstOrDefault\(\s*-1\s*\)", API)
    show("grep", g)
    compare(a, g)
    print("   kontrola V5 (0 oczekiwane) i pozytywna (ta sama sciezka, dowolne przypisanie SeasonNumber):")
    show("ast-grep V5 przypisania z FirstOrDefault(-1)", sg(rule, ["src/Sonarr.Api.V5"], name="c39v5"))
    show("grep V5", grep(r"SeasonNumbers\.FirstOrDefault\(\s*-1\s*\)", ["src/Sonarr.Api.V5"]))
    show("ast-grep V5 dowolne SeasonNumber = ...",
         sg({"kind": "assignment_expression", "has": {"field": "left", "regex": "^SeasonNumber$"}},
            ["src/Sonarr.Api.V5"], name="c39pos"))


@check("C40")
def c40():
    print("C40 GetMultiSeasonEpisodes i FindSceneMappings: po jednym miejscu wywolania (ParsingService:299, :411)")
    for nm in ("GetMultiSeasonEpisodes", "FindSceneMappings"):
        a = sg({"any": [call({"regex": f"^{nm}$"}), call(member(f"^{nm}$"))]}, [SRC], scope="nontest",
               name="c40_" + nm)
        show(f"ast-grep wywolania {nm}", a)
        g = grep(rf"\b{nm}\(", [SRC], scope="nontest")
        show("grep (z deklaracjami)", g)
        compare(a, g)
    guarded = dict(call({"regex": "^GetMultiSeasonEpisodes$"}))
    guarded["all"] = [
        {"inside": {"kind": "if_statement", "has": {"field": "condition", "regex": r"\.IsMultiSeason$"}, "stopBy": "end"}},
        {"inside": {"kind": "if_statement", "has": {"field": "condition", "regex": r"\.FullSeason$"}, "stopBy": "end"}}]
    show("ast-grep wywolanie pod if (FullSeason) { if (IsMultiSeason) }",
         sg(guarded, ["src/NzbDrone.Core/Parser/ParsingService.cs"], name="c40_if"))


@check("C41")
def c41():
    f = ["src/NzbDrone.Core/DecisionEngine/Specifications/MultiSeasonSpecification.cs"]
    print("C41 MultiSeasonSpecification nie czyta zrodla wyszukiwania (ciało IsSatisfiedBy bez information/SearchCriteria)")

    def in_body(rule):
        r = dict(rule)
        r["inside"] = {"kind": "block", "stopBy": "end",
                       "inside": {"kind": "method_declaration", "has": {"field": "name", "regex": "^IsSatisfiedBy$"}}}
        return r
    words = "information|SearchCriteria|searchCriteria|InteractiveSearch|UserInvokedSearch|ReleaseSource"
    a = sg(in_body(ident(f"^({words})$")), f, name="c41")
    show("ast-grep w ciele metody", a)
    g = grep(rf"\b({words})\b", f)
    show("grep w calym pliku (linia :18 to deklaracja parametru)", g)
    show("kontrola pozytywna: ta sama regula z 'subject'", sg(in_body(ident("^subject$")), f, name="c41pos"))


@check("C42")
def c42():
    print("C42 specyfikacje wyszukiwania: Contains na liscie sezonow (SeasonMatch:33-37, SingleEpisodeSearchMatch:47-51)")
    p = ["src/NzbDrone.Core/DecisionEngine"]
    a = sg(call(member("^Contains$", r"(?i)seasonNumbers$")), p, name="c42")
    show("ast-grep", a)
    g = grep(r"[Ss]easonNumbers\??\.Contains\(", p)
    show("grep", g)
    compare(a, g)
    show("ast-grep fallback == MappedSeasonNumber",
         sg({"kind": "binary_expression", "regex": r"==\s*\w+\.MappedSeasonNumber$"}, p, name="c42b"))


@check("C43")
def c43():
    print("C43 ProcessDecision (push, V3 :73, V5 :77) i ProcessDecisions (RSS i wyszukiwanie): miejsca wywolania")
    for nm in ("ProcessDecision", "ProcessDecisions"):
        a = sg(call(member(f"^{nm}$")), [SRC], scope="nontest", name="c43_" + nm)
        show(f"ast-grep {nm}", a)
        g = grep(rf"\.{nm}\(", [SRC], scope="nontest")
        show("grep", g, limit=0)
        compare(a, g)


@check("C44")
def c44():
    print("C44 IsQualifiedReport przepuszcza tylko Approved || TemporarilyRejected; Rejected = jest odrzucenie Permanent")
    f = ["src/NzbDrone.Core/Download/ProcessDownloadDecisions.cs"]
    show("ast-grep return w IsQualifiedReport",
         sg(inside_method({"kind": "return_statement"}, "^IsQualifiedReport$"), f, name="c44a"))
    a = sg(ident("^IsQualifiedReport$"), f, name="c44b")
    show("ast-grep uzycia IsQualifiedReport (z deklaracja)", a)
    g = grep(r"\bIsQualifiedReport\b", f)
    compare(a, g)
    show("ast-grep return we wlasciwosci Rejected (DownloadDecision)",
         sg({"kind": "return_statement", "inside": {"kind": "property_declaration", "stopBy": "end",
                                                    "has": {"field": "name", "regex": "^(Rejected|TemporarilyRejected|Approved)$"}}},
            ["src/NzbDrone.Core/DecisionEngine/DownloadDecision.cs"], name="c44c"))


@check("C45")
def c45():
    print("C45 DownloadAllowed: jedyne zrodlo w Core to Episodes.Any() (DownloadDecisionMaker:134), API kopiuje")
    rule = {"kind": "assignment_expression", "has": {"field": "left", "regex": r"(^|\.)DownloadAllowed$"}}
    a = sg(rule, [SRC], scope="nontest", name="c45")
    show("ast-grep", a)
    g = grep(r"\bDownloadAllowed\s*=[^=]", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C46")
def c46():
    print("C46 frontend: downloadAllowed czyta tylko InteractiveSearchResult (potwierdzenie przy !downloadAllowed)")
    a = fe_sg(fe_name("^downloadAllowed$"), [FE], "c46")
    show("ast-grep", a)
    g = grep(r"\bdownloadAllowed\b", [FE], include=FE_INC)
    show("grep", g, limit=0)
    compare(a, g)


@check("C47")
def c47():
    print("C47 RedownloadFailedDownloadService: bramki (:35-51) i Push per sezon / reszta (:64-89)")
    f = ["src/NzbDrone.Core/Download/RedownloadFailedDownloadService.cs"]
    show("ast-grep warunki if z return w Handle",
         sg({"kind": "if_statement", "has": {"kind": "return_statement", "stopBy": "end"},
             "inside": {"kind": "method_declaration", "has": {"field": "name", "regex": "^Handle$"}, "stopBy": "end"}},
            f, name="c47if"))
    a = sg(call(member("^Push$", "_commandQueueManager$")), f, name="c47")
    show("ast-grep _commandQueueManager.Push", a)
    g = grep(r"_commandQueueManager\.Push\(", f)
    compare(a, g)
    show("ast-grep new *SearchCommand", sg({"kind": "object_creation_expression",
                                           "has": {"field": "type", "regex": "SearchCommand$"}}, f, name="c47b"))


@check("C48")
def c48():
    print("C48 ManualImportService.Execute: GroupBy (SeriesId, SeasonNumber) dla nieśledzonych (:605-616)")
    f = ["src/NzbDrone.Core/MediaFiles/EpisodeImport/Manual/ManualImportService.cs"]
    a = sg(inside_method(call(member("^GroupBy$")), "^Execute$"), f, name="c48")
    show("ast-grep GroupBy w Execute", a)
    g = grep(r"\.GroupBy\(", f)
    show("grep GroupBy w calym pliku", g)
    compare(a, g)


@check("C49")
def c49():
    f = find_file("SeasonNumbersFormatterFixture", CORE_TEST)
    print("C49 SeasonNumbersFormatterFixture (:10-26): przypadki testowe; pusta lista: 0")
    show("ast-grep atrybuty TestCase", sg({"kind": "attribute", "has": {"field": "name", "regex": "^TestCase$"}}, f,
                                          name="c49tc"), limit=0)
    empty = {"any": [
        {"kind": "array_creation_expression", "regex": r"(\[\s*0\s*\]|\{\s*\})$"},
        {"kind": "implicit_array_creation_expression", "regex": r"\{\s*\}$"},
        {"kind": "collection_expression", "regex": r"^\[\s*\]$"},
        call({"regex": r"^(Array\.)?Empty"}),
        {"kind": "object_creation_expression", "regex": r"^new\s+List<int>\s*\(\s*\)$"}]}
    a = sg(empty, f, name="c49")
    show("ast-grep puste tablice/listy", a)
    g = grep(r"new\s*(int)?\s*\[\s*0?\s*\]\s*(\{\s*\})?\s*[,)]|Array\.Empty|\[\s*\]\s*[,)]|new List<int>\(\)", f)
    show("grep", g)
    compare(a, g)
    show("kontrola pozytywna: wszystkie tablice new[] { ... }",
         sg({"kind": "implicit_array_creation_expression"}, f, name="c49pos"), limit=0)


@check("C50")
def c50():
    f = find_file("MultiSeasonSpecificationFixture", CORE_TEST)
    print("C50 MultiSeasonSpecificationFixture: 3 testy (:44, :52, :61)")
    a = test_method_names(f, "c50")
    show("ast-grep metody testowe", a)
    g = grep(r"public void \w+\(", f)
    show("grep public void (z Setup)", g)
    compare(a, g)


@check("C51")
def c51():
    f = find_file("pending_releases_season_numbersFixture", CORE_TEST)
    print("C51 fixture migracji 237: 8 testow; jeden wiersz na test; \"seasonNumbers\": null: 0")
    show("ast-grep metody testowe", test_method_names(f, "c51t"), limit=0)
    calls = sg(dict(call({"regex": "^MigratePendingRelease$"}),
                    inside={"kind": "method_declaration", "stopBy": "end",
                            "has": {"kind": "attribute", "regex": "^Test", "stopBy": "end"}}), f, name="c51c")
    show("ast-grep wywolania MigratePendingRelease w testach", calls, limit=0)
    show("ast-grep .Row(...) (wstawienie wiersza)", sg(call(member("^Row$")), f, name="c51r"))
    rule = {"any": STRING_KINDS, "regex": r'seasonNumbers\\"\s*:\s*null'}
    a = sg(rule, f, name="c51n")
    show('ast-grep literaly z \\"seasonNumbers\\":null', a)
    g = grep(r'seasonNumbers\\"\s*:\s*null', f)
    show("grep", g)
    compare(a, g)
    show('kontrola pozytywna: ten sam wzorzec dla \\"seasonNumber\\":null (liczba pojedyncza)',
         sg({"any": STRING_KINDS, "regex": r'seasonNumber\\"\s*:\s*null'}, f, name="c51pos"))


@check("C52")
def c52():
    print("C52 SequenceEqual na SeasonNumbers: PendingReleaseService:286,300 (i inne)")
    a = sg(call(member("^SequenceEqual$", r"SeasonNumbers$")), [SRC], scope="nontest", name="c52")
    show("ast-grep", a)
    g = grep(r"SeasonNumbers\.SequenceEqual\(", [SRC], scope="nontest")
    show("grep", g, limit=0)
    compare(a, g)


@check("C53")
def c53():
    print("C53 statyczny parser w testach: MSPSFixture:27-28,34,48,84; AggregateEpisodesFixture:60-61; "
          "MultiSeasonImportFixture:76,216")
    files = (find_file("MultiSeasonPackSpecificationFixture", CORE_TEST) + find_file("AugmentEpisodesFixture", CORE_TEST)
             + find_file("MultiSeasonImportFixture", CORE_TEST))
    a = sg(call({"regex": r"^(NzbDrone\.Core\.)?(Parser\.)?(Parser|SceneChecker)\.[A-Za-z]+$"}), files, name="c53")
    ls = show("ast-grep", a)
    for fn, n in sorted(Counter(fl for fl, _ in ls).items()):
        print(f"      {short(fn)}: {n} linii")
    g = grep(r"\b(Parser|SceneChecker)\.(Parser\.)?[A-Z]\w*\(", files)
    show("grep", g, limit=0)
    compare(a, g)


@check("C54")
def c54():
    f = ["src/NzbDrone.Core.Test/MediaFiles/EpisodeImport/Aggregation/Aggregators/AggregateEpisodesFixture.cs"]
    print("C54 AggregateEpisodesFixture.cs zawiera klase AugmentEpisodesFixture")
    a = sg({"kind": "identifier", "inside": {"kind": "class_declaration", "field": "name"}}, f, name="c54")
    show("ast-grep nazwy klas", a)
    g = grep(r"\bclass\s+\w+", f)
    compare(a, g)


SECTION2_FIXTURES = ["SeasonParserFixture", "MultiSeasonPackSpecificationFixture", "ParsedEpisodeInfoFixture",
                     "ReleaseTypeFixture", "SeasonNumbersFormatterFixture", "GetEpisodesFixture",
                     "SceneMappingServiceFixture", "MultiSeasonSpecificationFixture", "SeasonMatchSpecificationFixture",
                     "StandardEpisodeSearch", "AugmentEpisodesFixture", "MultiSeasonImportFixture",
                     "MatchesFolderSpecificationFixture", "DownloadedEpisodesImportServiceFixture", "ImportFixture",
                     "TrackedDownloadServiceFixture", "RedownloadFailedDownloadServiceFixture", "RemovePendingFixture",
                     "RemovePendingObsoleteFixture", "ManualImportServiceFixture",
                     "pending_releases_season_numbersFixture", "EmbeddedDocumentConverterFixture",
                     "QueueResourceFixture", "ParsedEpisodeInfoResourceFixture", "NotificationServiceFixture",
                     "BroadcastheNetRequestGeneratorFixture", "HDBitsRequestGeneratorFixture"]


@check("C55")
def c55():
    print(f"C55 prawdziwa baza: z {len(SECTION2_FIXTURES)} fixture z sekcji 2 tylko migracja 237 (MigrationTest<T>)")
    T = [d for d in (f"src/{x}" for x in os.listdir(os.path.join(ROOT, "src"))) if "Test" in d]
    names = "|".join(SECTION2_FIXTURES)
    found = sg({"kind": "identifier", "regex": f"^({names})$", "inside": {"kind": "class_declaration", "field": "name"}},
               T, name="c55all")
    got = sorted(set(r["text"] for r in found))
    print(f"   znalezione klasy: {len(got)} z {len(SECTION2_FIXTURES)}; brak: "
          f"{sorted(set(SECTION2_FIXTURES) - set(got))}; ImportFixture w {sum(1 for r in found if r['text'] == 'ImportFixture')} plikach")
    rule = {"kind": "class_declaration", "all": [
        {"has": {"field": "name", "regex": f"^({names})$"}},
        {"has": {"kind": "base_list", "has": {"regex": "^(DbTest|MigrationTest|IntegrationTest)", "stopBy": "end"}}}]}
    a = sg(rule, T, name="c55")
    show("ast-grep klasy z bazowym DbTest/MigrationTest/IntegrationTest", a)
    g = grep(rf"class\s+({names})\b.*:\s*(DbTest|MigrationTest|IntegrationTest)", T)
    show("grep", g)
    for r in a:
        print("      ", short(r["file"]))


@check("C56")
def c56():
    print("C56 persystencja ParsedEpisodeInfo: tylko PendingRelease jest encja bazy; jeden konwerter (TableMapping:205)")
    tm = ["src/NzbDrone.Core/Datastore/TableMapping.cs"]
    props = sg({"kind": "property_declaration", "has": {"field": "type", "regex": r"^ParsedEpisodeInfo\??$"}}, [CORE],
               scope="nontest", name="c56p")
    show("ast-grep wlasciwosci typu ParsedEpisodeInfo w Core", props)
    owners = sg({"kind": "identifier", "inside": {
        "kind": "class_declaration", "field": "name",
        "has": {"kind": "property_declaration", "has": {"field": "type", "regex": r"^ParsedEpisodeInfo\??$"},
                "stopBy": "end"}}}, [CORE], scope="nontest", name="c56o")
    owner_names = sorted(set(r["text"] for r in owners))
    print("   klasy z taka wlasciwoscia:", owner_names)
    ents = sg({"kind": "generic_name", "regex": r"^Entity<"}, tm, name="c56e")
    ent_names = sorted(set(m.group(1).split(".")[-1] for m in (re.search(r"Entity<([\w.]+)", r["text"]) for r in ents)
                           if m))
    odd = [r["text"] for r in ents if not re.search(r"Entity<([\w.]+)", r["text"])]
    if odd:
        print("   !! nierozpoznane Entity<>:", odd)
    print(f"   encje Mapper.Entity<> w TableMapping: {len(ent_names)}; wsrod nich klasy z ParsedEpisodeInfo:",
          sorted(set(owner_names) & set(ent_names)))
    a = sg({"kind": "object_creation_expression", "has": {"field": "type", "regex": r"^EmbeddedDocumentConverter<ParsedEpisodeInfo>$"}},
           [SRC], scope="nontest", name="c56c")
    show("ast-grep new EmbeddedDocumentConverter<ParsedEpisodeInfo>", a)
    g = grep(r"EmbeddedDocumentConverter<ParsedEpisodeInfo>", [SRC], scope="nontest")
    compare(a, g)
    sn = sg({"kind": "identifier", "inside": {
        "kind": "class_declaration", "field": "name",
        "has": {"kind": "property_declaration", "has": {"field": "name", "regex": "^SeasonNumbers$"}, "stopBy": "end"}}},
        [SRC], scope="nontest", name="c56s")
    sn_names = sorted(set(r["text"] for r in sn))
    print("   klasy z wlasciwoscia SeasonNumbers:", sn_names, "; z nich encje bazy:", sorted(set(sn_names) & set(ent_names)))


@check("C57")
def c57():
    print("C57 SQL w runtime nie czyta JSON-a ParsedEpisodeInfo (literaly z ta nazwa tylko w migracjach)")
    a = sg({"any": STRING_KINDS, "regex": "ParsedEpisodeInfo"}, [CORE], scope="nontest", name="c57")
    show("ast-grep literaly napisowe z 'ParsedEpisodeInfo'", a)
    g = grep(r'(\\"|"")ParsedEpisodeInfo(\\"|"")|"ParsedEpisodeInfo"', [CORE], scope="nontest")
    show("grep", g)
    compare(a, g)
    print("   poza Datastore/Migration:", [f"{short(r['file'])}:{r['line']}" for r in a if "/Migration/" not in r["file"]])
    sql = {"any": STRING_KINDS, "regex": r"(?i)\b(SELECT|UPDATE|INSERT|DELETE|WHERE|json_extract)\b.*ParsedEpisodeInfo"}
    b = sg(sql, [CORE], scope="nontest", name="c57sql")
    show("  w tym SQL (SELECT/UPDATE/INSERT/DELETE/WHERE/json_extract)", b)
    compare(b, grep(r"\"(SELECT|UPDATE|INSERT|DELETE)\b.*ParsedEpisodeInfo", [CORE], scope="nontest"))


@check("C58")
def c58():
    print("C58 frontend 'multiSeasonPack': 4 pliki TS (ReleaseType.ts:6, getReleaseTypeName.ts:14, "
          "ReleaseTypeFilterBuilderRowValue.tsx:33, SelectReleaseTypeModalContent.tsx:41); en.json:1548")
    a = fe_sg({"kind": "string_fragment", "regex": "^multiSeasonPack$"}, [FE], "c58")
    show("ast-grep 'multiSeasonPack'", a)
    g = grep(r"['\"]multiSeasonPack['\"]", [FE], include=FE_INC)
    compare(a, g)
    t = fe_sg({"kind": "string_fragment", "regex": "^MultiSeasonPack$",
               "inside": {"kind": "call_expression", "stopBy": "end", "has": {"field": "function", "regex": "^translate$"}}},
              [FE], "c58t")
    show("ast-grep translate('MultiSeasonPack')", t)
    en = ["src/NzbDrone.Core/Localization/Core/en.json"]
    j = sg({"kind": "pair", "has": {"field": "key", "regex": r'^"(MultiSeasonPack|MultiSeason|Season(List|Range|Number)Token)"$'}},
           en, lang="json", name="c58j")
    show("ast-grep (json) klucze en.json", j)
    compare(j, grep(r'^\s*"(MultiSeasonPack|MultiSeason|Season(List|Range|Number)Token)"\s*:', en, include=("*.json",)))


@check("C59")
def c59():
    print("C59 ReleaseType jako string: odczyt Enum.TryParse (GrabbedReleaseInfo:26 i ...); ToString w CustomScript:88,139,190")
    rule = {"kind": "invocation_expression", "all": [
        {"has": {"field": "function", "regex": r"^Enum\.TryParse"}},
        {"has": {"kind": "declaration_expression", "regex": r"^ReleaseType\b", "stopBy": "end"}}]}
    a = sg(rule, [SRC], scope="nontest", name="c59")
    show("ast-grep Enum.TryParse(..., out ReleaseType)", a)
    g = grep(r"Enum\.TryParse.*\bout\s+ReleaseType\b", [SRC], scope="nontest")
    compare(a, g)
    b = sg(call(member("^ToString$", r"ReleaseType$")), [SRC], scope="nontest", name="c59b")
    show("ast-grep ReleaseType.ToString() w calym kodzie nietestowym", b)
    compare(b, grep(r"ReleaseType\??\.ToString\(", [SRC], scope="nontest"))


@check("C60")
def c60():
    f = ["frontend/src/Season/formatSeasonNumbers.ts"]
    print("C60 formatSeasonNumbers.ts: klucze tlumaczen (B10) i brak sortowania/deduplikacji (D7)")
    # string_fragment -> string -> arguments -> call_expression translate (bez stopBy: tylko bezposredni argument)
    show("ast-grep klucze translate('...')",
         sg({"kind": "string_fragment", "inside": {"kind": "string", "inside": {
             "kind": "arguments", "inside": {"kind": "call_expression",
                                             "has": {"field": "function", "regex": "^translate$"}}}}},
            f, lang="typescript", name="c60k"))

    def sorting(props):
        return {"any": [
            {"kind": "call_expression", "has": {"field": "function", "kind": "member_expression",
                                                "has": {"field": "property", "regex": f"^({props})$"}}},
            {"kind": "new_expression", "has": {"field": "constructor", "regex": "^Set$"}},
            {"kind": "identifier", "regex": "^(uniq|uniqBy|sortBy|orderBy)$"}]}
    a = sg(sorting("sort|toSorted|filter|reverse"), f, lang="typescript", name="c60")
    show("ast-grep sort/toSorted/filter/new Set/uniq", a)
    g = grep(r"\.(sort|toSorted|filter|reverse)\(|new Set|\b(uniq|uniqBy|sortBy|orderBy)\b", f, include=FE_INC)
    show("grep", g)
    compare(a, g)
    show("kontrola pozytywna: ta sama regula z 'join' w tym pliku", sg(sorting("join"), f, lang="typescript",
                                                                     name="c60pos"))
    show("kontrola pozytywna: regula sort/Set w OverrideMatchModalContent.tsx",
         sg(sorting("sort"), ["frontend/src/InteractiveSearch/OverrideMatch/OverrideMatchModalContent.tsx"], lang="tsx",
            name="c60pos2"))
    show("backend: Distinct/Order w SeasonNumbersFormatter",
         sg(call(member("^(Distinct|Order)$")), ["src/NzbDrone.Core/Parser/SeasonNumbersFormatter.cs"], name="c60b"))


@check("C61")
def c61():
    print("C61 formatSeasonNumbers: wywolania (kolejka, OverrideMatch, ReleaseSceneIndicator)")
    a = fe_sg({"kind": "call_expression", "has": {"field": "function", "regex": "^formatSeasonNumbers$"}}, [FE], "c61")
    show("ast-grep", a)
    g = grep(r"\bformatSeasonNumbers\(", [FE], include=FE_INC)
    show("grep (z deklaracja)", g)
    compare(a, g)


@check("C62")
def c62():
    f = ["src/NzbDrone.Core/Parser/SeasonNumbersFormatter.cs"]
    print("C62 SeasonNumbersFormatter: angielskie 'Season/Seasons' na sztywno (:14, :19, :22)")
    a = sg({"any": STRING_KINDS, "regex": r"^\$?\"Seasons?\b"}, f, name="c62")
    show("ast-grep", a)
    compare(a, grep(r"\$\"Seasons? ", f))


@check("C63")
def c63():
    f = ["src/NzbDrone.Core/CustomFormats/Specifications/ReleaseTypeSpecification.cs"]
    print("C63 ReleaseTypeSpecification porownuje rownoscia (:35)")
    a = sg({"kind": "binary_expression"}, f, name="c63")
    show("ast-grep wszystkie wyrazenia binarne", a)
    compare(a, grep(r"==|!=|HasFlag|&&|\|\|", f))


@check("C64")
def c64():
    f = ["src/NzbDrone.Core/Configuration/ConfigService.cs"]
    print("C64 domyslnie AutoRedownloadFailedFromInteractiveSearch = true (ConfigService:155)")
    a = sg({"kind": "invocation_expression", "all": [
        {"has": {"field": "function", "regex": "^GetValueBoolean$"}},
        {"has": {"field": "arguments", "regex": r"\"AutoRedownloadFailed(FromInteractiveSearch)?\",\s*true"}}]}, f, name="c64")
    show("ast-grep", a)
    compare(a, grep(r"GetValueBoolean\(\"AutoRedownloadFailed(FromInteractiveSearch)?\",\s*true\)", f))


@check("C65")
def c65():
    print("C65 U2: synchroniczne handlery EpisodeImportedEvent i ich EventHandleOrder")
    a = sg({"kind": "generic_name", "regex": r"^IHandle<EpisodeImportedEvent>$",
            "inside": {"kind": "base_list", "stopBy": "end"}}, [SRC], scope="nontest", name="c65")
    show("ast-grep IHandle<EpisodeImportedEvent> w base_list", a)
    compare(a, grep(r"IHandle<EpisodeImportedEvent>", [SRC], scope="nontest"))
    show("ast-grep IHandleAsync<EpisodeImportedEvent>",
         sg({"kind": "generic_name", "regex": r"^IHandleAsync<EpisodeImportedEvent>$"}, [SRC], scope="nontest",
            name="c65async"))
    o = sg({"kind": "attribute", "has": {"field": "name", "regex": "^EventHandleOrder$"},
            "inside": {"kind": "method_declaration", "stopBy": "end",
                       "has": {"field": "parameters", "regex": r"^\(EpisodeImportedEvent\b"}}}, [SRC], scope="nontest",
           name="c65o")
    show("ast-grep [EventHandleOrder] na Handle(EpisodeImportedEvent)", o)
    oa = sg({"kind": "attribute", "has": {"field": "name", "regex": "^EventHandleOrder$"}}, [SRC], scope="nontest",
            name="c65all")
    show("kontrola pozytywna: wszystkie [EventHandleOrder] w kodzie", oa)
    compare(oa, grep(r"\[EventHandleOrder\(", [SRC], scope="nontest"))


@check("C66")
def c66():
    print("C66 specyfikacje wstrzykiwane tylko jako IEnumerable<> (ImportDecisionMaker:35, DownloadDecisionMaker:33)")
    iface = r"I(Import|Download)DecisionEngineSpecification"
    a = sg({"kind": "generic_name", "regex": rf"^IEnumerable<{iface}>$"}, [SRC], scope="nontest", name="c66")
    show("ast-grep IEnumerable<I*DecisionEngineSpecification>", a)
    compare(a, grep(rf"IEnumerable<{iface}>", [SRC], scope="nontest"))
    rest = sg({"kind": "identifier", "regex": f"^{iface}$",
               "not": {"inside": {"any": [{"kind": "base_list"}, {"kind": "generic_name", "regex": "^IEnumerable<"}],
                                  "stopBy": "end"}}}, [SRC], scope="nontest", name="c66r")
    show("ast-grep pozostale uzycia nazw interfejsow (poza base_list i IEnumerable<>)", rest)


@check("C67")
def c67():
    f = ["src/NzbDrone.Core/Parser/Parser.cs"]
    print("C67 Parser.cs: jedna petla po ReportTitleRegex (:787); regexy 'Multi-season pack' (:96 anime, :220)")
    show("ast-grep identyfikator ReportTitleRegex", sg(ident("^ReportTitleRegex$"), f, name="c67a"))
    show("ast-grep foreach ... in ReportTitleRegex",
         sg({"kind": "foreach_statement", "has": {"field": "right", "regex": "^ReportTitleRegex$"}}, f, name="c67b"))
    compare(sg(ident("^ReportTitleRegex$"), f, name="c67a2"), grep(r"\bReportTitleRegex\b", f))
    a = sg({"kind": "comment", "regex": "(?i)multi-season pack"}, f, name="c67c")
    show("ast-grep komentarze 'Multi-season pack'", a)
    compare(a, grep(r"//.*[Mm]ulti-season pack", f))


@check("C68")
def c68():
    print("C68 MaxFolderDepth = 3 (:13) uzyte raz (:84); AggregateEpisodes pomija info z FullSeason (:38, :44)")
    f = ["src/NzbDrone.Core/MediaFiles/EpisodeImport/Specifications/MultiSeasonPackSpecification.cs"]
    a = sg(ident("^MaxFolderDepth$"), f, name="c68a")
    show("ast-grep MaxFolderDepth", a)
    compare(a, grep(r"\bMaxFolderDepth\b", f))
    f2 = ["src/NzbDrone.Core/MediaFiles/EpisodeImport/Aggregation/Aggregators/AggregateEpisodes.cs"]
    b = sg({"kind": "prefix_unary_expression", "regex": r"^!\w+\.FullSeason$"}, f2, name="c68b")
    show("ast-grep !x.FullSeason", b)
    compare(b, grep(r"!\w+\.FullSeason\b", f2))


@check("C69")
def c69():
    print("C69 tekst 'multi-season pack' (asercja MultiSeasonImportFixture:209) w odrzuceniu tylko w MSPS:41")
    lit = {"any": STRING_KINDS, "regex": "multi-season pack"}
    a = sg(lit, [SRC], scope="nontest", name="c69")
    show("ast-grep literaly (wielkosc liter jak w asercji)", a)
    compare(a, grep(r"\"[^\"]*multi-season pack", [SRC], scope="nontest"))
    show("  w tym argument Reject(...)", sg(dict(lit, inside={"kind": "invocation_expression", "stopBy": "end",
                                                             "has": {"field": "function", "regex": r"\.Reject$"}}),
                                          [SRC], scope="nontest", name="c69r"))
    show("test: Contains(\"multi-season pack\")", sg(dict(lit, inside={"kind": "invocation_expression", "stopBy": "end",
                                                                      "has": {"field": "function", "regex": r"\.Contains$"}}),
                                                   [CORE_TEST], name="c69t"))


@check("C70")
def c70():
    print("C70 InvalidSeasonOrEpisode: jedyny producent ImportDecisionMaker (:126-139); RejectedImportService po Count == 1")
    a = sg(member("^InvalidSeasonOrEpisode$", "^ImportRejectionReason$"), [SRC], scope="nontest", name="c70")
    show("ast-grep ImportRejectionReason.InvalidSeasonOrEpisode", a)
    compare(a, grep(r"ImportRejectionReason\.InvalidSeasonOrEpisode\b", [SRC], scope="nontest"))
    f = ["src/NzbDrone.Core/Download/CompletedDownloadService.cs"]
    b = sg(call(member("^Process$", "_rejectedImportService$")), f, name="c70b")
    show("ast-grep _rejectedImportService.Process", b)
    compare(b, grep(r"_rejectedImportService\.Process\(", f))
    show("  w tym pod if (... Count == 1)",
         sg(dict(call(member("^Process$", "_rejectedImportService$")),
                 inside={"kind": "if_statement", "stopBy": "end",
                         "has": {"field": "condition", "regex": r"Count\s*==\s*1"}}), f, name="c70c"))


@check("C71")
def c71():
    print("C71 historia: wiersz Grabbed na odcinek z ReleaseType (HistoryService:146, :180); v3 kolejka: wiersz na odcinek")
    f = ["src/NzbDrone.Core/History/HistoryService.cs"]
    grabbed = {"kind": "method_declaration", "has": {"field": "parameters", "regex": r"^\(EpisodeGrabbedEvent\b"},
               "stopBy": "end"}
    show("ast-grep foreach w Handle(EpisodeGrabbedEvent)",
         sg({"kind": "foreach_statement", "inside": grabbed}, f, name="c71a"))
    show("ast-grep Data.Add(\"ReleaseType\", ...) wewnatrz tego foreach",
         sg({"kind": "invocation_expression", "regex": r"^history\.Data\.Add\(\"ReleaseType\"",
             "inside": {"kind": "foreach_statement", "stopBy": "end", "inside": grabbed}}, f, name="c71b"))
    q = ["src/NzbDrone.Core/Queue/ObsoleteQueueService.cs"]
    show("ast-grep yield w foreach w MapQueue (v3)",
         sg(inside_method({"kind": "yield_statement", "inside": {"kind": "foreach_statement", "stopBy": "end"}},
                          "^MapQueue$"), q, name="c71q"))


FE_TABLE = {  # pliki frontendu wymienione w raporcie (sekcja 1 "Punkty styku", B6, B8, B13)
    "Activity/Queue/QueueRow.tsx", "Activity/Queue/EpisodeCellContent.tsx", "Activity/Queue/EpisodeTitleCellContent.tsx",
    "typings/Queue.ts", "InteractiveSearch/useReleases.ts", "InteractiveSearch/InteractiveSearchResult.tsx",
    "InteractiveSearch/ReleaseSceneIndicator.tsx", "InteractiveSearch/OverrideMatch/OverrideMatchModalContent.tsx",
    "InteractiveImport/Episode/SelectEpisodeModalContent.tsx", "InteractiveImport/Season/SelectSeasonModalContent.tsx",
    "InteractiveImport/ReleaseType.ts", "Season/formatSeasonNumbers.ts", "Parse/ParseResult.tsx",
    "Episode/getReleaseTypeName.ts", "Parse/ParseModel.ts", "Components/Filter/Builder/ReleaseTypeFilterBuilderRowValue.tsx",
    "InteractiveImport/ReleaseType/SelectReleaseTypeModalContent.tsx"}
FE_OTHER_CONCEPT = re.compile(r"^frontend/src/(Series/|AddSeries/|Components/Form/Select/SeasonTypeSelectInput)")


@check("C72")
def c72():
    print("C72 frontend: kompletnosc listy plikow funkcji (seasonNumbers, isMultiSeason, multiSeason*, "
          "formatSeasonNumbers, queue seasons)")
    names = "seasonNumbers|isMultiSeason|multiSeason|multiSeasonPack|MultiSeasonPack|formatSeasonNumbers"
    rule = {"any": [fe_name(f"^({names})$"), {"kind": "string_fragment", "regex": f"^({names})$"}]}
    a = fe_sg(rule, [FE], "c72")
    qs = fe_sg(fe_name("^seasons$"), ["frontend/src/Activity/Queue", "frontend/src/typings/Queue.ts"], "c72q")
    allr = [r for r in a + qs if not FE_OTHER_CONCEPT.search(r["file"])]
    g = [r for r in grep(rf"\b({names})\b", [FE], include=FE_INC) if not FE_OTHER_CONCEPT.search(r["file"])]
    g += grep(r"\bseasons\b", ["frontend/src/Activity/Queue", "frontend/src/typings/Queue.ts"], include=FE_INC)
    compare(allr, g)
    files = Counter(r["file"].replace("frontend/src/", "") for r in allr)
    print(f"   pliki (bez Series/, AddSeries/, SeasonTypeSelectInput): {len(files)}")
    for fn in sorted(files):
        print(f"      {'   ' if fn in FE_TABLE else 'NEW'} {fn}: {files[fn]} linii  "
              f"{sorted(set(r['line'] for r in allr if r['file'].endswith(fn)))}")
    print("   w raporcie, ale bez trafien:", sorted(FE_TABLE - set(files)))


@check("C73")
def c73():
    f = ["src/NzbDrone.Core.Test/ParserTests/SeasonParserFixture.cs"]
    print("C73 D3: 'S01 S03 S04' -> [1,3,4] (:121), 'S01 S04' -> [1..4] (:122)")
    a = sg({"kind": "attribute", "regex": r"\"Series Title S01 (S03 )?S04\""}, f, name="c73")
    show("ast-grep", a)
    compare(a, grep(r"\"Series Title S01 (S03 )?S04\"", f))


@check("C74")
def c74():
    f = ["src/NzbDrone.Core/Datastore/Migration/237_pending_releases_season_numbers.cs"]
    print("C74 I7: migracja 237 sprawdza tylko == null (:41), bez JTokenType.Null")
    show("ast-grep x[...] == null", sg({"kind": "binary_expression", "all": [
        {"has": {"field": "left", "kind": "element_access_expression"}},
        {"has": {"field": "right", "kind": "null_literal"}}]}, f, name="c74a"))
    a = sg(member("^Null$", "^JTokenType$"), f, name="c74")
    show("ast-grep JTokenType.Null", a)
    compare(a, grep(r"JTokenType\.Null\b", f))
    show("kontrola pozytywna: dowolne JTokenType.*", sg(member("^[A-Z]\\w*$", "^JTokenType$"), f, name="c74pos"))


@check("C75")
def c75():
    print("C75 cache RemoteEpisode na 30 min (V5 ReleaseController:282, V3 analogicznie)")
    paths = ["src/Sonarr.Api.V5/Release/ReleaseController.cs", "src/Sonarr.Api.V3/Indexers/ReleaseController.cs"]
    a = sg({"kind": "invocation_expression", "all": [
        {"has": {"field": "function", "regex": r"_remoteEpisodeCache\.Set$"}},
        {"has": {"field": "arguments", "regex": r"TimeSpan\.FromMinutes\(30\)"}}]}, paths, name="c75")
    show("ast-grep", a)
    compare(a, grep(r"_remoteEpisodeCache\.Set\(.*TimeSpan\.FromMinutes\(30\)", paths))


@check("C76")
def c76():
    print("C76 frontend wola /api/v5 (fetchJson.ts:37); inne korzenie API: 0")
    a = fe_sg({"any": [{"kind": "string_fragment", "regex": r"/api/v\d"}, {"kind": "template_string", "regex": r"/api/v\d"}]},
              [FE], "c76")
    show("ast-grep literaly z /api/vN", a)
    compare(a, grep(r"/api/v[0-9]", [FE], include=FE_INC))


SECTION2_TEST_ANCHORS = {  # klasa fixture -> linie metod testowych cytowane w tabeli sekcji 2
    "SceneMappingServiceFixture": [380, 399, 415], "ManualImportServiceFixture": [62, 70],
    "QueueResourceFixture": [13, 35], "ParsedEpisodeInfoResourceFixture": [12, 22],
    "BroadcastheNetRequestGeneratorFixture": [131], "HDBitsRequestGeneratorFixture": [61],
    "ImportFixture": [342, 356], "DownloadedEpisodesImportServiceFixture": [509], "AugmentEpisodesFixture": [58],
    "EmbeddedDocumentConverterFixture": [31], "StandardEpisodeSearch": [86, 100],
    "RedownloadFailedDownloadServiceFixture": [108, 121, 132], "MultiSeasonSpecificationFixture": [44, 52, 61],
    "SeasonMatchSpecificationFixture": [31], "MultiSeasonImportFixture": [171], "NotificationServiceFixture": [73]}


@check("C77")
def c77():
    print("C77 kotwice testow z tabeli sekcji 2: kazda cytowana linia to nazwa metody testowej")
    T = [d for d in (f"src/{x}" for x in os.listdir(os.path.join(ROOT, "src"))) if "Test" in d]
    names = "|".join(SECTION2_TEST_ANCHORS)
    owners = sg({"kind": "identifier", "regex": f"^({names})$", "inside": {"kind": "class_declaration", "field": "name"}},
                T, name="c77o")
    files = {r["text"]: r["file"] for r in owners}
    ok = bad = 0
    for cls, want in SECTION2_TEST_ANCHORS.items():
        f = [files[cls]]
        got = {r["line"]: r["text"] for r in test_method_names(f, "c77_" + cls)}
        gr = {r["line"] for r in grep(r"public (async Task|void) \w+\(", f)}
        for ln in want:
            hit = ln in got
            ok, bad = ok + hit, bad + (not hit)
            print(f"   {'OK ' if hit else 'NIE'} {short(f[0])}:{ln}  {got.get(ln, '-')}"
                  f"  (grep public void/async Task w tej linii: {'tak' if ln in gr else 'nie'})")
    print(f"   kotwice zgodne: {ok}, niezgodne: {bad}")


@check("C78")
def c78():
    print("C78 zdrowie parsowania: pliki z wezlami ERROR (tam reguly ast-grep moga po cichu nic nie znalezc)")
    cs = sg({"kind": "ERROR"}, [SRC], name="c78cs")
    ts = fe_sg({"kind": "ERROR"}, [FE], "c78fe")
    for label, res in (("C# (src)", cs), ("TS/TSX (frontend/src)", ts)):
        per = Counter(r["file"] for r in res)
        print(f"   {label}: {len(per)} plikow z ERROR")
        for fn, n in sorted(per.items()):
            first = min(r["line"] for r in res if r["file"] == fn)
            print(f"      {short(fn)}: {n} wezlow ERROR, pierwszy w linii {first}")
    print("   przyczyna w BroadcastheNetRequestGeneratorFixture (pierwszy ERROR za ta linia):")
    show("grep interpolowany verbatim z \"\" ($@\"\"\"...)", grep(r'\$@"""', [
        "src/NzbDrone.Core.Test/IndexerTests/BroadcastheNetTests/BroadcastheNetRequestGeneratorFixture.cs"]))


if __name__ == "__main__":
    want = sys.argv[1:] or list(CHECKS)
    for cid in want:
        print("=" * 100)
        CHECKS[cid]()
