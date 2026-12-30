import { useEffect, useState } from "react";

export function useBlobAddress(blob: Blob) {
  const [address, setAddress] = useState<string>();

  useEffect(() => {
    const created = URL.createObjectURL(blob);
    setAddress(created);
    return () => URL.revokeObjectURL(created);
  }, [blob]);

  return address;
}

export function Media({ blob, isVideo, name }: { blob: Blob; isVideo: boolean; name: string }) {
  const address = useBlobAddress(blob);

  if (!address) {
    return null;
  }

  return isVideo ? (
    <video src={address} aria-label={name} controls muted loop playsInline />
  ) : (
    <img src={address} alt={name} />
  );
}
