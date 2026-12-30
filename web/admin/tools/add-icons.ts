import { addIcons, readList, writeList } from "./icons.ts";

const list = readList();
writeList(addIcons(list, [...Object.keys(list.lucide), ...process.argv.slice(2)]));
