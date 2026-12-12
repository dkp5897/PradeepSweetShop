import { useState } from "react";
import { Alert, Box, Button, Stack, TextField, Typography, ToggleButton, ToggleButtonGroup } from "@mui/material";
import { api } from "../api";
import { useCustomer } from "../context/customerContext";

export default function CustomerSignIn({ linking = false, initialName = "", onSuccess }) {
  const { refresh } = useCustomer();
  const [type, setType] = useState("Mobile");
  const [destination, setDestination] = useState("");
  const [fullName, setFullName] = useState(initialName);
  const [challenge, setChallenge] = useState(null);
  const [code, setCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const submit = async event => {
    event.preventDefault();
    if (busy) return;
    setBusy(true); setError("");
    try {
      if (!challenge) {
        setChallenge(await api.customerChallenge({ contactType: type, destination: destination.trim() }, linking));
      } else {
        await api.customerVerify({ challengeId: challenge.challengeId, code, fullName: fullName.trim() || null });
        await refresh();
        onSuccess?.();
      }
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  };
  return <Box component="form" onSubmit={submit}>
    <Stack spacing={2}>
      <Typography variant="h6">{linking ? "Verify a login contact" : "Sign in or create your customer account"}</Typography>
      <Typography color="text.secondary">{linking ? "Verify the new contact before it can be used to sign in. Accounts are never merged automatically." : "First order? Verify your mobile to create your account. Next time, use your mobile or a verified linked email. Your delivery details will be saved to your account."}</Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {!challenge ? <>
        <ToggleButtonGroup exclusive value={type} onChange={(_, next) => { if (next) { setType(next); setDestination(""); } }} size="small" aria-label="Verification method">
          <ToggleButton value="Mobile">Mobile</ToggleButton><ToggleButton value="Email">Email</ToggleButton>
        </ToggleButtonGroup>
        <TextField label={type === "Mobile" ? "Mobile number" : "Email address"} type={type === "Mobile" ? "tel" : "email"} autoComplete={type === "Mobile" ? "tel" : "email"} required value={destination} onChange={event => setDestination(event.target.value)} disabled={busy} slotProps={{ htmlInput: { maxLength: type === "Mobile" ? 25 : 254 } }} />
      </> : <>
        <Alert severity="info">{challenge.message} The code expires in 5 minutes.</Alert>
        <TextField label="6-digit verification code" required autoComplete="one-time-code" value={code} onChange={event => setCode(event.target.value)} disabled={busy} slotProps={{ htmlInput: { inputMode: "numeric", pattern: "[0-9]{6}", maxLength: 6 } }} />
        <Button onClick={() => { setChallenge(null); setCode(""); setError(""); }} disabled={busy}>Change contact or request a new code</Button>
      </>}
      {!linking && <TextField label="Full name (required for a new account)" autoComplete="name" value={fullName} onChange={event => setFullName(event.target.value)} disabled={busy} slotProps={{ htmlInput: { maxLength: 100, minLength: 2 } }} />}
      <Button type="submit" variant="contained" disabled={busy}>{busy ? "Please wait..." : challenge ? "Verify and continue" : "Send verification code"}</Button>
    </Stack>
  </Box>;
}
