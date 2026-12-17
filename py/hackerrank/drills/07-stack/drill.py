# DRILL 07 — zásobník na listu
#
# Napiš:
#
#   def balanced(s: str) -> bool
#
# s obsahuje jen znaky ()[]{}. Vrať True, když jsou závorky správně
# uzávorkované a vnořené: "([]{})" ano, "([)]" ne, "((" ne, ")" ne, "" ano.
#
# Sval: `stack = []`; push = `stack.append(ch)`, pop = `stack.pop()`,
# peek = `stack[-1]` — a nikdy nepopovat prázdný stack (IndexError = Go
# panic). Dict uzavírací → otevírací šetří if-y; na konci `return not stack`.
#
# 🧨 Trik `while "()" in s: s = s.replace("()", "")` je O(n²) — test má
# vnoření do hloubky 10^5. Rekurze tam narazí na limit 1000 zanoření.
#
#   uv run pytest hackerrank/drills/07-stack
