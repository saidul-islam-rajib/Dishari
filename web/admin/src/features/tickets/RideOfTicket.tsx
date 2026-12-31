import { useTexts } from "@/shared/texts.ts";
import { Moment, Notice } from "@/shared/ui/basics.tsx";
import { Facts, Group, type ShownFact } from "@/shared/ui/layout.tsx";
import { Amount } from "@/shared/ui/Money.tsx";
import type { RideFacts, RidePlace } from "./tickets.ts";

const placeDecimals = 5;

export function RideOfTicket({ ride }: { ride: RideFacts | null }) {
  const { write } = useTexts();

  return (
    <Group title={write("dashboard.ticket_ride")}>
      {ride ? <Ride ride={ride} /> : <Notice tone="warn">{write("dashboard.ticket_ride_missing")}</Notice>}
    </Group>
  );
}

function Ride({ ride }: { ride: RideFacts }) {
  const { write } = useTexts();
  const nameOf = ({ name, latitude, longitude }: RidePlace) =>
    name ?? `${latitude.toFixed(placeDecimals)}, ${longitude.toFixed(placeDecimals)}`;
  const moments = [
    { title: "dashboard.ticket_ride_booked", at: ride.bookedAt },
    { title: "dashboard.ticket_ride_arrived", at: ride.arrivedAt },
    { title: "dashboard.ticket_ride_started", at: ride.startedAt },
    { title: "dashboard.ticket_ride_ended", at: ride.endedAt },
  ] as const;
  const facts: ShownFact[] = [
    {
      title: "dashboard.ticket_ride_asked_by",
      value: write(ride.isRider ? "dashboard.ticket_ride_rider" : "dashboard.ticket_ride_customer"),
    },
    { title: "dashboard.ticket_ride_way", value: ride.booked.map(nameOf).join(" → ") },
    ...(ride.left
      ? [
          {
            title: "dashboard.ticket_ride_left" as const,
            value: write("dashboard.ticket_ride_left_at", {
              place: nameOf(ride.left),
              metres: ride.leftMetresAway ?? 0,
            }),
          },
        ]
      : []),
    ...moments.flatMap(({ title, at }) => (at ? [{ title, value: <Moment at={at} /> }] : [])),
    { title: "dashboard.ticket_ride_price", value: <Amount paisa={ride.totalPaisa} /> },
    { title: "dashboard.ticket_ride_to_pay", value: <Amount paisa={ride.toPayPaisa} /> },
    {
      title: "dashboard.ticket_ride_paid",
      value: write("dashboard.ticket_ride_paid_says", {
        customer: write(ride.customerSaysPaid ? "dashboard.yes" : "dashboard.no"),
        rider: write(ride.riderSaysPaid ? "dashboard.yes" : "dashboard.no"),
      }),
    },
  ];

  return <Facts facts={facts} />;
}
