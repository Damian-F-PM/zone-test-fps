# Bezpieczne wyrażenia parametrów (jak "Change Parameters" w Fusion 360).
# Bez bpy: testowalne samodzielnie.

import ast
import math
import re

NAME_RE = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")


def _deg(f):
    return lambda x: f(math.radians(x))


# Funkcje trygonometryczne biorą stopnie (jak w CAD-ach)
FUNCS = {
    "sqrt": math.sqrt, "abs": abs, "min": min, "max": max, "round": round,
    "floor": math.floor, "ceil": math.ceil,
    "sin": _deg(math.sin), "cos": _deg(math.cos), "tan": _deg(math.tan),
    "asin": lambda x: math.degrees(math.asin(x)),
    "acos": lambda x: math.degrees(math.acos(x)),
    "atan": lambda x: math.degrees(math.atan(x)),
}
CONSTS = {"pi": math.pi, "PI": math.pi}

_ALLOWED = (
    ast.Expression, ast.BinOp, ast.UnaryOp, ast.Call, ast.Name, ast.Load, ast.Constant,
    ast.Add, ast.Sub, ast.Mult, ast.Div, ast.Pow, ast.Mod, ast.FloorDiv, ast.USub, ast.UAdd,
)

RESERVED = set(FUNCS) | set(CONSTS)


class ExprError(Exception):
    pass


def parse(text):
    text = (text or "").strip()
    if "(" not in text:
        text = text.replace(",", ".")  # przecinek dziesiętny: "12,5"
    if not text:
        raise ExprError("puste wyrażenie")
    try:
        tree = ast.parse(text, mode="eval")
    except SyntaxError as e:
        raise ExprError(f"błąd składni: {e.msg}")
    for node in ast.walk(tree):
        if not isinstance(node, _ALLOWED):
            raise ExprError(f"niedozwolone: {type(node).__name__}")
        if isinstance(node, ast.Call):
            if not isinstance(node.func, ast.Name) or node.func.id not in FUNCS or node.keywords:
                raise ExprError("dozwolone funkcje: " + ", ".join(sorted(FUNCS)))
        if isinstance(node, ast.Constant) and not isinstance(node.value, (int, float)):
            raise ExprError("tylko liczby")
    return tree, text


def names(text):
    """Nazwy parametrów użyte w wyrażeniu (bez funkcji i stałych)."""
    tree, _ = parse(text)
    out = []
    for node in ast.walk(tree):
        if isinstance(node, ast.Name) and node.id not in RESERVED and node.id not in out:
            out.append(node.id)
    return out


def evaluate(text, values):
    tree, _ = parse(text)
    env = dict(CONSTS)
    env.update(FUNCS)
    for n in names(text):
        if n not in values:
            raise ExprError(f"nieznany parametr: {n}")
        env[n] = values[n]
    try:
        return float(eval(compile(tree, "<parametr>", "eval"), {"__builtins__": {}}, env))
    except ZeroDivisionError:
        raise ExprError("dzielenie przez zero")
    except (ValueError, TypeError, OverflowError) as e:
        raise ExprError(str(e))


def evaluate_all(exprs):
    """exprs: {nazwa: wyrażenie}. Zwraca ({nazwa: wartość}, {nazwa: błąd}).

    Kolejność wg zależności; cykle i błędy zgłaszane per parametr.
    """
    values, errors = {}, {}
    state = {}

    def visit(n, stack):
        if n in values or n in errors:
            return
        if state.get(n) == "visiting":
            raise ExprError("zależność cykliczna: " + " → ".join(stack + [n]))
        state[n] = "visiting"
        try:
            deps = names(exprs[n])
            for d in deps:
                if d not in exprs:
                    raise ExprError(f"nieznany parametr: {d}")
                visit(d, stack + [n])
                if d in errors:
                    raise ExprError(f"błąd w parametrze {d}")
            values[n] = evaluate(exprs[n], values)
        except ExprError as e:
            errors[n] = str(e)
        state[n] = "done"

    for n in exprs:
        try:
            visit(n, [])
        except ExprError as e:
            errors.setdefault(n, str(e))
    return values, errors


def rename_in(text, old, new):
    """Zamienia nazwę parametru w wyrażeniu (całe słowa)."""
    return re.sub(rf"\b{re.escape(old)}\b", new, text or "")
