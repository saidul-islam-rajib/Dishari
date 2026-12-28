# Wallet and payments

[All requirement areas](README.md)

## REQ-322: Everything the Pathao wallet does

**Status:** Scope open · **Agreed:** Decided

Pathao Pay can add, send, request and withdraw money, also from a cash machine. It can send to a group, split bills, pay in stores with Bangla QR, pay bills, recharge phones and metro cards, donate, and pay again by itself every month. It sells entertainment and game subscriptions, has a card, shows spending and budgets, and gives statements. Suggested way: build them one by one with the licensed partner.

**Example:** Salma and Nila eat together. Salma pays, and Nila sends half from her wallet.

**How to check:** Each function has a test with pretend money.

## REQ-323: Identity check for the wallet

**Status:** Scope open · **Agreed:** Decided

National ID and a live face check, as Pathao Pay does. Limits can be changed by admin. The licensed partner confirms them against the Bangladesh Bank rules. Pathao has this.

**Example:** Salma opens her wallet for the first time. She scans her ID, and it is ready after the check.

**How to check:** Without the check, the wallet can't hold or send money.

## REQ-324: Wallet lock and limits

**Status:** Scope open · **Agreed:** Suggested, then approved

A secret PIN or fingerprint, daily limits, and a stop for unusual payments.

**Example:** Someone takes Nila's open phone and tries to send money. Without the PIN, nothing moves.

**How to check:** After several wrong PINs, the wallet locks and the owner is told.

## REQ-325: Payment that is stuck

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Shown as "waiting", never as failed when the money has gone. Checked again by itself.

**Example:** bKash took the money, but the app has no answer. Salma sees "Waiting" and isn't asked to pay again.

**How to check:** A cut connection during a test payment ends in one correct result.

## REQ-326: Money sent to the wrong person

**Status:** Scope open · **Agreed:** Suggested, then approved

The name is shown before sending. Clear steps if it still happens, without promising the money back.

**Example:** Nila types one wrong number. She sees a name she doesn't know and stops.

**How to check:** The receiver's name appears before every transfer.

## REQ-327: Freeze a wallet fairly

**Status:** Scope open · **Agreed:** Suggested, then approved

For fraud or a legal order, with a reason and a review. The owner's own money isn't lost.

**Example:** Jamal's account is blocked for false trips. His earlier honest earnings are still paid.

**How to check:** A blocked user can still get back money that is theirs.

## REQ-328: Rules for discounts

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Dates, limits, who pays and what happens after a refund. Misuse is found.

**Example:** Someone opens five accounts for one offer. The app sees the same phone and stops four.

**How to check:** One discount can't be used twice by the same person with two accounts.

## REQ-329: Daily check that all money matches

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Trips, orders, payments, refunds, fees and payouts. Differences go to the team.

**Example:** One refund was sent twice. The next morning Rafi sees the difference and corrects it.

**How to check:** A planted error of Tk 1 is found the same day.

## REQ-330: Pay restaurants and shops on time

**Status:** Later · **Agreed:** Suggested, then approved

Each sees orders, fees, refunds and the next payment. The 2021 rules say within 10 days.

**Example:** Mitu sees 60 orders and two refunds. The amount in her bank is the same.

**How to check:** The statement equals the money paid in a test month.

## REQ-350: Keep orders going when a bank or bKash is down

**Status:** Undeveloped · **Agreed:** Suggested, then approved

Show which payment ways don't work and offer another one. Hold a parcel for some days before returning it. Sellers see that their money is recorded and safe.

**Example:** bKash stops on Tuesday. Salma's parcel is held until Thursday and isn't sent back.

**How to check:** With a payment company switched off in a test, no order is returned for that reason alone.

## REQ-417: Pay later

**Status:** Scope open · **Agreed:** Decided

Pathao has this. Suggested way: a small limit, a clear date and no hidden cost. The owner finds the licensed partner.

**Example:** Salma's salary comes on Sunday. She pays for Friday's food on Monday, with no surprise fee.

**How to check:** The limit can't be passed, and the full cost is shown before use.
