/**
 * Reads a native `<select>` option value back into its contract enum.
 *
 * Signal Forms binds select values as strings, so a numeric enum option travels as
 * its decimal string; the API boundary converts it back to the enum value. The
 * provided enum object validates the value, so an empty option (meaning "no
 * selection") and any value outside the enum yield undefined.
 */
export function enumValue<T extends number>(
  values: Record<string, T | string>,
  value: string,
): T | undefined {
  const parsed = Number(value);
  if (value === '' || !Number.isInteger(parsed) || !Object.hasOwn(values, String(parsed)))
    return undefined;
  return parsed as T;
}
