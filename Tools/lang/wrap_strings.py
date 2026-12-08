# 게임 코드의 한국어 문자열을 번역 장치로 감싼다 (PLAN_STEAM 6-1, 12-07).
#   python wrap_strings.py <Assets/Scripts 폴더> [--dry]
#
#  - "글"                      → Lang.T("글")
#  - "글 " + x + "초"          → Lang.F("글 {0}초", x)            (이어 붙인 글은 한 문장으로 모은다: 번역할 때 어순을 바꿀 수 있게)
#  - a + b + "글"              → Lang.F("{0}글", a + b)           (첫 문자열 앞은 한 덩어리: C# 은 그 앞을 먼저 더한다)
#  - $"글 {x:F1}"              → Lang.F("글 {0:F1}", x)
#  - 건드리지 않는 것: Debug.Log 안, case, const, 특성([Header] 등), 비교(==, !=, Contains·StartsWith 등의 인자), 이미 Lang.T/F 안.
#    이것들은 '남김' 목록으로 낸다 (한국어 열쇠로 비교하는 곳은 번역하면 깨지므로 따로 고친다).
# 한국어로는 글이 그대로 나온다 (Lang.T 가 원문을 돌려준다).
import re, sys, glob, os

HANGUL = re.compile(r'[\uac00-\ud7a3]')
LOGS = {"Log", "LogError", "LogWarning", "LogFormat", "LogErrorFormat", "LogWarningFormat", "LogException", "Assert"}
CMP_METHODS = {"Contains", "StartsWith", "EndsWith", "IndexOf", "LastIndexOf", "Replace", "Split", "Equals", "Trim", "TrimEnd", "TrimStart", "CompareTo", "ContainsKey", "TryGetValue", "Remove"}
OPS = ["<<=", ">>=", "??=", "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "=>", "??", "?.", "::", "<<", ">>"]
# 사슬(+ 로 이은 것)의 왼쪽·오른쪽 끝을 정하는 것
STOP = {",", ";", "{", "}", "=", "+=", "-=", "=>", "?", ":", "==", "!=", "<", ">", "<=", ">=", "&&", "||", "??", "return", "yield", "throw", "case", "else", "in", "out", "ref", "??=", "*=", "/=", "|=", "&="}


class Tok:
    __slots__ = ("k", "s", "a", "b")
    def __init__(s, k, text, a, b): s.k = k; s.s = text; s.a = a; s.b = b
    def __repr__(s): return "%s:%r" % (s.k, s.s)


def tokenize(src):
    """k: ws, com, str (일반·축자·보간), chr, num, id, op"""
    out = []; i = 0; n = len(src)
    while i < n:
        c = src[i]
        if c in " \t\r\n":
            j = i
            while j < n and src[j] in " \t\r\n": j += 1
            out.append(Tok("ws", src[i:j], i, j)); i = j; continue
        if src.startswith("//", i):
            j = src.find("\n", i); j = n if j < 0 else j
            out.append(Tok("com", src[i:j], i, j)); i = j; continue
        if src.startswith("/*", i):
            j = src.find("*/", i + 2); j = n if j < 0 else j + 2
            out.append(Tok("com", src[i:j], i, j)); i = j; continue
        m = re.match(r'(\$@|@\$|\$|@)?"', src[i:i + 3])
        if m:
            j = string_end(src, i, m.group(1) or "")
            out.append(Tok("str", src[i:j], i, j)); i = j; continue
        if c == "'":
            j = i + 1
            while j < n and src[j] != "'": j += 2 if src[j] == "\\" else 1
            out.append(Tok("chr", src[i:j + 1], i, j + 1)); i = j + 1; continue
        if c.isdigit() or (c == "." and i + 1 < n and src[i + 1].isdigit()):
            m = re.match(r'[0-9.]+(?:[eE][+-]?\d+)?[fFdDmMuUlL]*|0[xX][0-9a-fA-F]+', src[i:])
            out.append(Tok("num", m.group(0), i, i + len(m.group(0)))); i += len(m.group(0)); continue
        if c.isalpha() or c == "_" or c == "@" or ord(c) > 127:
            m = re.match(r'@?[\w]+', src[i:])
            out.append(Tok("id", m.group(0), i, i + len(m.group(0)))); i += len(m.group(0)); continue
        for op in OPS:
            if src.startswith(op, i):
                out.append(Tok("op", op, i, i + len(op))); i += len(op); break
        else:
            out.append(Tok("op", c, i, i + 1)); i += 1
    return out


def string_end(src, i, pre):
    verb = "@" in pre; interp = "$" in pre
    j = i + len(pre) + 1; n = len(src); depth = 0
    while j < n:
        c = src[j]
        if interp and depth == 0 and c == "{":
            if src.startswith("{{", j): j += 2; continue
            depth = 1; j += 1; continue
        if interp and depth > 0:
            if c == "{": depth += 1
            elif c == "}": depth -= 1
            elif c == '"':   # 구멍 안의 문자열
                j = string_end(src, j, ""); continue
            j += 1; continue
        if not verb and c == "\\": j += 2; continue
        if c == '"':
            if verb and src.startswith('""', j): j += 2; continue
            return j + 1
        j += 1
    return n


def sig(toks):
    """의미 있는 토큰의 번호 (공백·주석 뺀 것)"""
    return [i for i, t in enumerate(toks) if t.k not in ("ws", "com")]


def match_close(toks, S, p):
    """S 위치 p 의 ( [ { 와 짝인 닫는 괄호의 S 위치"""
    o = toks[S[p]].s; c = {"(": ")", "[": "]", "{": "}"}[o]; d = 0
    for q in range(p, len(S)):
        s = toks[S[q]].s
        if toks[S[q]].k != "op": continue
        if s == o: d += 1
        elif s == c:
            d -= 1
            if d == 0: return q
    return len(S) - 1


def match_open(toks, S, p):
    c = toks[S[p]].s; o = {")": "(", "]": "[", "}": "{"}[c]; d = 0
    for q in range(p, -1, -1):
        s = toks[S[q]].s
        if toks[S[q]].k != "op": continue
        if s == c: d += 1
        elif s == o:
            d -= 1
            if d == 0: return q
    return 0


def is_hangul_str(t): return t.k == "str" and HANGUL.search(t.s)


def literal_body(t):
    """일반 문자열이면 따옴표 안 (이스케이프 그대로), 아니면 None"""
    if t.s.startswith('"') and t.s.endswith('"'): return t.s[1:-1]
    if t.s.startswith('@"'):   # 축자 → 일반 이스케이프
        b = t.s[2:-1].replace('""', '"')
        return b.replace("\\", "\\\\").replace('"', '\\"').replace("\r", "").replace("\n", "\\n")
    return None


def fmt_escape(body): return body.replace("{", "{{").replace("}", "}}")


def interp_to_format(t):
    """$"…{x:F1}…" → (형식 본문, [인자]) 또는 None (축자 보간은 손대지 않음)"""
    s = t.s
    if not s.startswith('$"'): return None
    body = s[2:-1]; out = []; args = []; i = 0; n = len(body)
    while i < n:
        c = body[i]
        if c == "\\": out.append(body[i:i + 2]); i += 2; continue
        if body.startswith("{{", i) or body.startswith("}}", i): out.append(body[i:i + 2]); i += 2; continue
        if c == "{":
            d = 1; j = i + 1
            while j < n and d > 0:
                if body[j] == '"': j = string_end(body, j, ""); continue
                if body[j] == "{": d += 1
                elif body[j] == "}": d -= 1
                j += 1
            hole = body[i + 1:j - 1]
            # 형식 지정 ":F1", 정렬 ",5" (구멍 안 괄호·문자열 밖의 첫 : 나 ,)
            expr, spec = split_hole(hole)
            out.append("{%d%s}" % (len(args), spec)); args.append(expr.strip()); i = j; continue
        out.append(c); i += 1
    return "".join(out), args


def split_hole(hole):
    d = 0; i = 0; n = len(hole)
    while i < n:
        c = hole[i]
        if c == '"': i = string_end(hole, i, ""); continue
        if c in "([{": d += 1
        elif c in ")]}": d -= 1
        elif c == "?" and d == 0:   # 삼항 연산자는 괄호로 싸여 있어야 한다 (C# 규칙) → 여기 오지 않는다
            pass
        elif c in ":," and d == 0: return hole[:i], hole[i:]
        i += 1
    return hole, ""


class Wrapper:
    def __init__(s, path):
        s.path = path; s.left = []; s.count = {"T": 0, "F": 0, "interp": 0}

    def run(s, src):
        return s.transform(src, 0)

    def transform(s, src, base_line):
        toks = tokenize(src); S = sig(toks)
        edits = []   # (시작 글자, 끝 글자, 새 글)
        done = set()
        for p, ti in enumerate(S):
            t = toks[ti]
            if ti in done or not is_hangul_str(t): continue
            why = s.skip_reason(toks, S, p)
            if why:
                s.left.append((s.line_of(src, t.a) + base_line, why, t.s[:60])); continue
            chain = s.chain(toks, S, p)
            if chain is None:
                s.left.append((s.line_of(src, t.a) + base_line, "사슬 모양 모름", t.s[:60])); continue
            lo, hi, terms = chain
            new = s.build(src, toks, S, terms, base_line)
            if new is None:
                s.left.append((s.line_of(src, t.a) + base_line, "사슬을 못 만듦", t.s[:60])); continue
            a = toks[S[lo]].a; b = toks[S[hi]].b
            # 이 사슬 안에서 먼저 감싼 것(삼항 안의 글 등)은 버린다: sub() 가 다시 감쌌다
            edits = [e for e in edits if not (a <= e[0] and e[1] <= b)]
            edits.append((a, b, new))
            for q in range(lo, hi + 1): done.add(S[q])
        out = src
        for a, b, new in sorted(edits, reverse=True):
            out = out[:a] + new + out[b:]
        return out

    @staticmethod
    def line_of(src, pos): return src.count("\n", 0, pos) + 1

    def skip_reason(s, toks, S, p):
        prev = toks[S[p - 1]] if p > 0 else None
        nxt = toks[S[p + 1]] if p + 1 < len(S) else None
        if prev is not None and prev.s == "case": return "case"
        if prev is not None and prev.s in ("==", "!="): return "비교"
        if nxt is not None and nxt.s in ("==", "!="): return "비교"
        if nxt is not None and nxt.s == "=>" : return "switch 갈래"
        # 매개변수 기본값 (string s = "…") 은 상수여야 한다
        if prev is not None and prev.s == "=" and p > 2 and toks[S[p - 2]].k == "id" and (toks[S[p - 3]].k == "id" or toks[S[p - 3]].s in (">", "]", "?")):
            d = 0
            for r in range(p - 1, -1, -1):
                x = toks[S[r]]
                if x.s in (")", "]", "}"): d += 1
                elif x.s in ("(", "[", "{"):
                    if d: d -= 1; continue
                    if x.s == "(": return "기본값"
                    break
                elif x.s == ";" and d == 0: break
        # 이 줄(문장)에 const
        q = p
        while q > 0 and toks[S[q - 1]].s not in (";", "{", "}"): q -= 1
        stmt = [toks[S[r]].s for r in range(q, p)]
        if "const" in stmt: return "const"
        if stmt and stmt[0] == "[" : return "특성"
        # 둘러싼 호출들
        d = 0
        for r in range(p - 1, -1, -1):
            x = toks[S[r]]
            if x.k != "op": continue
            if x.s in (")", "]", "}"): d += 1
            elif x.s in ("(", "[", "{"):
                if d > 0: d -= 1; continue
                if x.s == "[":
                    # 특성 [Header("…")]
                    if r == 0 or toks[S[r - 1]].s in (";", "{", "}", "]"): return "특성"
                    continue
                if x.s == "{": break   # 블록·초기화 목록의 시작: 더 바깥은 보지 않는다
                f = toks[S[r - 1]] if r > 0 else None
                if f is not None and f.k == "id":
                    if f.s in LOGS and r > 1 and toks[S[r - 2]].s == "." and r > 2 and toks[S[r - 3]].s == "Debug": return "로그"
                    if f.s in ("T", "F") and r > 2 and toks[S[r - 2]].s == "." and toks[S[r - 3]].s == "Lang": return "이미"
                    if f.s in CMP_METHODS and r > 1 and toks[S[r - 2]].s in (".", "?."): return "비교(" + f.s + ")"
        return None

    def chain(s, toks, S, p):
        """p 의 문자열이 든 + 사슬: (첫 S 위치, 끝 S 위치, [(lo, hi) 항목들]) — 첫 항목은 첫 문자열 앞의 덩어리일 수 있다"""
        # 왼쪽 끝
        q = p - 1; d = 0
        while q >= 0:
            x = toks[S[q]]
            if x.k == "op" and x.s in (")", "]"):
                q = match_open(toks, S, q) - 1; continue
            if x.k == "op" and (x.s in ("(", "[") or x.s in STOP): break
            if x.k == "id" and x.s in STOP: break
            q -= 1
        lo = q + 1
        # 오른쪽 끝
        q = p + 1
        while q < len(S):
            x = toks[S[q]]
            if x.k == "op" and x.s in ("(", "["):
                q = match_close(toks, S, q) + 1; continue
            if x.k == "op" and (x.s in (")", "]") or x.s in STOP): break
            if x.k == "id" and x.s in STOP: break
            q += 1
        hi = q - 1
        # 깊이 0 의 + 로 항목 나누기
        terms = []; start = lo; q = lo
        while q <= hi:
            x = toks[S[q]]
            if x.k == "op" and x.s in ("(", "["): q = match_close(toks, S, q) + 1; continue
            if x.k == "op" and x.s == "+":
                if q == start: return None   # 단항 + 는 모른다
                terms.append((start, q - 1)); start = q + 1
            q += 1
        terms.append((start, hi))
        if any(a > b for a, b in terms): return None
        # 깊이 0 에 + 말고 다른 이항 연산자(- * /)가 있는 항목은 괜찮다 (항목 안). 단 문자열 항목은 토큰 하나여야 한다.
        for a, b in terms:
            if any(is_hangul_str(toks[S[r]]) for r in range(a, b + 1)) and a != b and not s.has_call(toks, S, a, b):
                if not (a == b): return None
        # 첫 문자열 앞의 항목들은 한 덩어리
        first = None
        for k, (a, b) in enumerate(terms):
            if a == b and toks[S[a]].k == "str": first = k; break
        if first is None: return None
        if first > 0: terms = [(terms[0][0], terms[first - 1][1])] + terms[first:]
        return lo, hi, terms

    @staticmethod
    def has_call(toks, S, a, b):
        return any(toks[S[r]].s == "(" for r in range(a, b + 1))

    def build(s, src, toks, S, terms, base_line):
        if len(terms) == 1:
            t = toks[S[terms[0][0]]]
            if t.s.startswith('$'):
                r = interp_to_format(t)
                if r is None: return None
                body, args = r
                s.count["interp"] += 1
                if not args: return 'Lang.T("%s")' % body
                return 'Lang.F("%s", %s)' % (body, ", ".join(s.sub(a, base_line) for a in args))
            if t.s.startswith('@'):
                b = literal_body(t); s.count["T"] += 1
                return 'Lang.T("%s")' % b
            s.count["T"] += 1
            return "Lang.T(%s)" % t.s
        fmt = []; args = []
        for a, b in terms:
            t = toks[S[a]]
            if a == b and t.k == "str":
                if t.s.startswith('$'):
                    r = interp_to_format(t)
                    if r is None: return None
                    body, hole_args = r
                    # 형식 번호를 지금까지의 인자 뒤로 민다
                    body = re.sub(r'(?<!\{)\{(\d+)', lambda m: "{" + str(int(m.group(1)) + len(args)), body)
                    fmt.append(body); args += [s.sub(x, base_line) for x in hole_args]; continue
                b_ = literal_body(t)
                if b_ is None: return None
                fmt.append(fmt_escape(b_)); continue
            text = src[toks[S[a]].a:toks[S[b]].b]
            text = re.sub(r'\s*\n\s*', " ", text).strip()
            fmt.append("{%d}" % len(args)); args.append(s.sub(text, base_line))
        s.count["F"] += 1
        if not args: return 'Lang.T("%s")' % "".join(fmt).replace("{{", "{").replace("}}", "}")
        return 'Lang.F("%s", %s)' % ("".join(fmt), ", ".join(args))

    def sub(s, text, base_line):
        """인자 안의 한글 문자열도 감싼다"""
        if not HANGUL.search(text): return text
        return s.transform(text, base_line)


def main():
    root = sys.argv[1]; dry = "--dry" in sys.argv
    total = {"T": 0, "F": 0, "interp": 0}; left = []
    for f in sorted(glob.glob(os.path.join(root, "**", "*.cs"), recursive=True)):
        if f.endswith("Lang.cs"): continue
        src = open(f, encoding="utf-8", newline="").read()
        if not HANGUL.search(src): continue
        w = Wrapper(f); out = w.run(src)
        for k in total: total[k] += w.count[k]
        for ln, why, s_ in w.left: left.append("%s:%d\t%s\t%s" % (os.path.relpath(f, root), ln, why, s_))
        if out != src and not dry:
            open(f, "w", encoding="utf-8", newline="").write(out)
    print("감쌈 T %d, F(이어 붙임) %d, 보간 %d" % (total["T"], total["F"], total["interp"]))
    print("남김 %d" % len(left))
    for x in left: print("  " + x)


if __name__ == "__main__":
    main()
