import { createHash, randomBytes, randomUUID } from "node:crypto";
import { readFile } from "node:fs/promises";
import { type APIRequestContext, type APIResponse, expect } from "@playwright/test";

interface Message {
  address: string;
  text: string;
}

const partBytes = 5 * 1024 * 1024;
const adult = "1990-01-01";
const patience = { timeout: 60_000 };
export const firstCheck = { timeout: 10 * 60_000 };
const fingerprint = (content: Buffer) => createHash("sha256").update(content).digest();

async function read<T>(answer: APIResponse): Promise<T> {
  expect(answer.ok(), `${answer.url()} ${await answer.text()}`).toBe(true);
  const text = await answer.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

async function askCode(request: APIRequestContext, number: string) {
  const secret = randomBytes(32).toString("base64url");
  const { phoneId } = await read<{ phoneId: string }>(
    await request.post("/api/accounts/phones", {
      data: { installId: randomUUID(), secret, system: "Android", appVersion: "1.0.0" },
    }),
  );
  const code = await read<{ requestId: string; digits: number; channel: string }>(
    await request.post("/api/accounts/codes", {
      data: { phone: { phoneId, secret }, number, language: "en" },
    }),
  );
  return { ...code, phoneId, secret };
}

export const askWay = async (request: APIRequestContext, number: string) =>
  (await askCode(request, number)).channel;

export async function signUpRider(request: APIRequestContext, number: string, name: string) {
  const { requestId, digits, phoneId, secret } = await askCode(request, number);
  let code: string | undefined;
  await expect(async () => {
    const messages = await read<Message[]>(await request.get("/api/accounts/pretend/messages"));
    const text = messages.findLast((sent) => sent.address === number)?.text;
    code = text?.match(new RegExp(`\\b\\d{${digits}}\\b`))?.[0];
    expect(code).toBeDefined();
  }).toPass(patience);
  const { access_token } = await read<{ access_token: string }>(
    await request.post("/api/accounts/connect/token", {
      form: {
        grant_type: "phone_code",
        phone_id: phoneId,
        phone_secret: secret,
        request_id: requestId,
        code: code ?? "",
        name,
      },
    }),
  );
  return { Authorization: `Bearer ${access_token}` };
}

export type Rider = Awaited<ReturnType<typeof signUpRider>>;

export async function sendPicture(request: APIRequestContext, headers: Rider, path: string) {
  const picture = await readFile(path);
  const part = fingerprint(picture);
  const id = randomUUID();
  await read(await request.post("/api/accounts/account/age", { headers, data: { birthDate: adult } }));
  await expect(async () => {
    await read(
      await request.post("/api/evidence/uploads", {
        headers,
        data: {
          id,
          contentType: "image/jpeg",
          bytes: picture.length,
          partBytes,
          fingerprint: fingerprint(part).toString("hex"),
        },
      }),
    );
  }).toPass(patience);
  await read(
    await request.put(`/api/evidence/uploads/${id}/parts/1`, {
      headers: { ...headers, "Part-Fingerprint": part.toString("hex") },
      data: picture,
    }),
  );
  await read(await request.post("/api/evidence/uploads/finish", { headers, data: { id } }));
  await expect(async () => {
    const { state } = await read<{ state: string }>(
      await request.get(`/api/evidence/uploads/${id}`, { headers }),
    );
    expect(state).toBe("Checked");
  }).toPass(firstCheck);
  return id;
}

export const sendReport = async (request: APIRequestContext, headers: Rider, report: object) =>
  read(await request.post("/api/evidence/reports", { headers, data: { id: randomUUID(), ...report } }));
