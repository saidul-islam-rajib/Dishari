import { Link } from "react-router";
import type { FraudSign } from "@/features/reviews/reviews.ts";
import { type TextKey, useTexts } from "@/shared/texts.ts";
import { type Column, Table } from "@/shared/ui/basics.tsx";
import { pageOfRider, type Rider, shortId } from "./riders.ts";

export function RiderLink({ id }: { id: string }) {
  const { write } = useTexts();
  return <Link to={pageOfRider(id)}>{write("dashboard.rider_named", { id: shortId(id) })}</Link>;
}

export function Signs({ signs }: { signs: FraudSign[] }) {
  const { write } = useTexts();
  return (
    signs.length > 0 && (
      <ul>
        {signs.map((sign) => (
          <li key={sign}>{write(`dashboard.sign.${sign}`)}</li>
        ))}
      </ul>
    )
  );
}

export function RiderTable({ label, riders, empty }: { label: string; riders: Rider[]; empty: TextKey }) {
  const { write } = useTexts();
  const columns: Column<Rider>[] = [
    { title: "dashboard.rider", show: ({ accountId }) => <RiderLink id={accountId} /> },
    { title: "dashboard.trust", show: ({ trust }) => trust },
    {
      title: "dashboard.trusted",
      show: ({ trusted }) => write(trusted ? "dashboard.yes" : "dashboard.no"),
    },
    { title: "dashboard.signs", show: ({ signs }) => <Signs signs={signs} /> },
    { title: "dashboard.locked_files", show: ({ lockedFiles }) => lockedFiles },
    { title: "dashboard.step", show: ({ step }) => step && write(`dashboard.step.${step}`) },
  ];

  return (
    <Table label={label} rows={riders} columns={columns} keyOf={({ accountId }) => accountId} empty={empty} />
  );
}
