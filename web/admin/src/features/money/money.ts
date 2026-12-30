import { useQuery } from "@tanstack/react-query";
import { readPayments } from "@/shared/session.ts";
import { findText, useTexts } from "@/shared/texts.ts";
import type { Tone } from "@/shared/ui/layout.tsx";
import { usePaged } from "@/shared/ui/paged.tsx";

export type PaymentState = "Open" | "Paid" | "Expired" | "Withdrawn";
export type RefundState = "Approval" | "Sending" | "Sent" | "Moved" | "Stopped";
export type RefundCause =
  "PaidTwice" | "PaidLate" | "WrongAmount" | "Withdrawn" | "PaidTooMuch" | "NotReal" | "Decided";
export type RefundRoute = "Company" | "ByHand" | "Place";
export type PayoutState = "Approval" | "Sending" | "Sent" | "Refused" | "Stopped";
export type AccountState = "Asked" | "Testing" | "InUse" | "Old" | "Refused" | "Failed";
export type LineState = "Open" | "Used" | "SetAside";
export type DifferenceKind = "MissingInBook" | "MissingAtCompany" | "OtherAmount" | "MissingAtBank";

export interface Payment {
  kind: string;
  orderId: string;
  personId: string;
  paisa: number;
  backPaisa: number;
  isCash: boolean;
  way: string | null;
  state: PaymentState;
  at: string;
}

export interface Refund {
  id: string;
  kind: string;
  orderId: string;
  personId: string;
  paisa: number;
  cause: RefundCause;
  route: RefundRoute;
  state: RefundState;
  reason: string | null;
  askedBy: string | null;
  madeAt: string;
  endedAt: string | null;
}

export interface Payout {
  id: string;
  accountId: string;
  paisa: number;
  state: PayoutState;
  isAsked: boolean;
  way: string | null;
  lastDigits: string | null;
  madeAt: string;
  endedAt: string | null;
}

export interface CompanyAccount {
  id: string;
  state: AccountState;
  holder: string;
  bank: string;
  branch: string;
  lastDigits: string;
  askedBy: string;
  askedAt: string;
}

export interface CompanyRoom {
  isReady: boolean;
  hasPaymentCompany: boolean;
  accounts: CompanyAccount[];
}

export interface Difference {
  id: string;
  day: string;
  kind: DifferenceKind;
  reference: string;
  bookPaisa: number;
  otherPaisa: number;
}

export interface CheckRoom {
  money: {
    companyPaisa: number;
    onTheWayPaisa: number;
    owedPaisa: number;
    promisedPaisa: number;
    feesPaisa: number;
  };
  isLow: boolean;
  days: { day: string; payments: number; differences: number; checkedAt: string }[];
  open: Difference[];
}

export interface BankLine {
  id: string;
  bankNumber: string;
  day: string;
  text: string;
  paisa: number;
  state: LineState;
}

export interface BankListAnswer {
  added: number;
  known: number;
  matched: number;
  open: number;
}

export const moneyPath = "/admin/daily-check";
export const paymentsPath = "/admin/payments";
export const refundsPath = "/admin/refunds";
export const payoutsPath = "/admin/payouts";
export const companyPath = "/admin/company";
export const bankPath = "/admin/bank-lines";
export const moneyKey = ["money"];

export const useMoneyRoom = () =>
  useQuery({ queryKey: [...moneyKey, "room"], queryFn: () => readPayments<CheckRoom>(moneyPath) });

export const useCompany = () =>
  useQuery({ queryKey: [...moneyKey, "company"], queryFn: () => readPayments<CompanyRoom>(companyPath) });

export const usePayments = (filter: Record<string, string>) =>
  usePaged<Payment>({
    queryKey: [...moneyKey, "payments"],
    path: paymentsPath,
    filter,
    from: "before",
    idOf: ({ at }) => at,
    load: readPayments,
  });

const byId = ({ id }: { id: string }) => id;

export const useRefunds = (filter: Record<string, string>) =>
  usePaged<Refund>({
    queryKey: [...moneyKey, "refunds"],
    path: refundsPath,
    filter,
    from: "after",
    idOf: byId,
    load: readPayments,
  });

export const usePayouts = (filter: Record<string, string>) =>
  usePaged<Payout>({
    queryKey: [...moneyKey, "payouts"],
    path: payoutsPath,
    filter,
    from: "after",
    idOf: byId,
    load: readPayments,
  });

export const useBankLines = (filter: Record<string, string>) =>
  usePaged<BankLine>({
    queryKey: [...moneyKey, "bank"],
    path: bankPath,
    filter,
    from: "after",
    idOf: byId,
    load: readPayments,
  });

export const tones: Record<PaymentState | RefundState | PayoutState | AccountState | LineState, Tone> = {
  Open: "warn",
  Paid: "good",
  Expired: "quiet",
  Withdrawn: "quiet",
  Approval: "warn",
  Sending: "info",
  Sent: "good",
  Moved: "good",
  Stopped: "quiet",
  Refused: "bad",
  Asked: "warn",
  Testing: "info",
  InUse: "good",
  Old: "quiet",
  Failed: "bad",
  Used: "good",
  SetAside: "quiet",
};

export function useMoneyNames() {
  const { write } = useTexts();
  const name = (prefix: string, key: string) => {
    const text = findText(`${prefix}.${key}`);
    return text ? write(text) : key;
  };

  return {
    nameOrder: (kind: string) => name("app.order", kind),
    nameWay: (way: string) => name("app.pay_way", way),
  };
}
