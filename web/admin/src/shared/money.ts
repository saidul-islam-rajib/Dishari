import { useTexts } from "./texts.ts";

const paisaInTaka = 100;
const region = "IN";

export function useMoney() {
  const { write, language } = useTexts();

  return (paisa: number) => {
    const taka = Math.abs(paisa) / paisaInTaka;
    const digits = Number.isInteger(taka) ? 0 : 2;
    const amount = new Intl.NumberFormat(`${language}-${region}`, {
      minimumFractionDigits: digits,
      maximumFractionDigits: digits,
    }).format(taka);
    return write(paisa < 0 ? "app.taka_minus" : "app.taka", { amount });
  };
}

export const toPaisa = (taka: string | undefined) => Math.round(Number(taka) * paisaInTaka) || 0;
