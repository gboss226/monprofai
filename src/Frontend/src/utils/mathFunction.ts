import { compile, EvalFunction } from 'mathjs'

/**
 * Turns a school expression of x ("2*x^2 - 3", "sqrt(x)", "ln(x)") into a function, with mathjs (no eval).
 * French conventions: ln is the natural log, log the base-10 log. Returns null if the expression does not parse.
 */
export function toFunction(expression: string): ((x: number) => number) | null {
  const normalized = expression
    .replace(/,/g, '.')
    .replace(/\blog\(/g, 'log10(')
    .replace(/\bln\(/g, 'log(')
  let compiled: EvalFunction
  try {
    compiled = compile(normalized)
  } catch {
    return null
  }
  return (x: number) => {
    try {
      const y = compiled.evaluate({ x })
      return typeof y === 'number' && Number.isFinite(y) ? y : NaN
    } catch {
      return NaN
    }
  }
}
