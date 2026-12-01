import { describe, expect, it } from "vitest";
import { escapeCsv, toCsv } from "./csv";
import { addDays, day, num } from "./format";

describe("csv", () => {
  it("escapes separators, quotes and formulas", () => {
    expect(escapeCsv('a,"b"')).toBe('"a,""b"""');
    expect(escapeCsv("=SUM(A1)")).toBe("'=SUM(A1)");
    expect(escapeCsv(-5)).toBe("-5");
    expect(escapeCsv(null)).toBe("");
  });

  it("keeps missing values empty instead of zero and starts with a BOM", () => {
    const csv = toCsv(["Mã", "Tồn"], [["PEACH", null], ["OCEAN", 0]], ["Kho: SANOVA"]);
    expect(csv.startsWith("﻿")).toBe(true);
    expect(csv).toContain("PEACH,\r\n");
    expect(csv).toContain("OCEAN,0\r\n");
  });
});

describe("format", () => {
  it("never turns missing data into zero", () => {
    expect(num(null)).toBe("Chưa đủ dữ liệu");
    expect(num(0)).toBe("0");
    expect(num(23832)).toBe("23.832");
  });

  it("handles business dates without timezone shifts", () => {
    expect(day("2026-11-24")).toBe("24/11/2026");
    expect(addDays("2026-11-30", 1)).toBe("2026-12-01");
    expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
  });
});
