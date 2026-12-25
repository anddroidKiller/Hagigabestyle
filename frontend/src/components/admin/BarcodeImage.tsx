import { useEffect, useRef } from "react";
import JsBarcode from "jsbarcode";

type Props = {
  value: string;
  height?: number;
};

function formatFor(value: string): string {
  if (/^\d{13}$/.test(value)) return "EAN13";
  if (/^\d{12}$/.test(value)) return "UPC";
  if (/^\d{8}$/.test(value)) return "EAN8";
  return "CODE128";
}

export default function BarcodeImage({ value, height = 40 }: Props) {
  const svgRef = useRef<SVGSVGElement>(null);

  useEffect(() => {
    if (!svgRef.current) return;
    const options = { height, width: 1.4, margin: 0, displayValue: false, background: "transparent" };
    let valid = false;
    try {
      JsBarcode(svgRef.current, value, { ...options, format: formatFor(value), valid: (v) => { valid = v; } });
    } catch {
      valid = false;
    }
    // A wrong check digit makes the EAN/UPC encoders reject the value; CODE128 accepts anything.
    if (!valid) JsBarcode(svgRef.current, value, { ...options, format: "CODE128" });
  }, [value, height]);

  return <svg ref={svgRef} style={{ maxWidth: "100%", display: "block" }} />;
}
