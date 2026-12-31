import { useState } from "react";
import { Alert, Box, Button, Stack, TextField, Typography, ToggleButton, ToggleButtonGroup } from "@mui/material";
import { api } from "../api";
import { useCustomer } from "../context/customerContext";

export default function CustomerSignIn({ linking = false, mobileOnly = false, initialName = "", onSuccess }) {
  const { refresh } = useCustomer();
  const [type, setType] = useState("Mobile");
  const activeType = mobileOnly ? "Mobile" : type;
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
        setChallenge(await api.customerChallenge({ contactType: activeType, destination: destination.trim() }, linking));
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
      <Typography variant="h6">
        {mobileOnly && linking
          ? "Verify your mobile number to place an order"
          : linking
            ? "Verify a login contact"
            : "Sign in or create your customer account"}
      </Typography>
      <Typography color="text.secondary">
        {mobileOnly && linking
          ? "Your account was created with email. Verify your mobile number once to place Cash on Delivery orders."
          : linking
            ? "Verify the new contact before it can be used to sign in. Accounts are never merged automatically."
            : "Sign in or create your account using your mobile number or email. Cash on Delivery orders require a verified mobile number."}
      </Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {!challenge ? <>
        {!mobileOnly && (
          <ToggleButtonGroup exclusive value={activeType} onChange={(_, next) => { if (next) { setType(next); setDestination(""); } }} size="small" aria-label="Verification method">
            <ToggleButton value="Mobile">Mobile</ToggleButton><ToggleButton value="Email">Email</ToggleButton>
          </ToggleButtonGroup>
        )}
        <TextField label={activeType === "Mobile" ? "Mobile number" : "Email address"} type={activeType === "Mobile" ? "tel" : "email"} autoComplete={activeType === "Mobile" ? "tel" : "email"} required value={destination} onChange={event => setDestination(event.target.value)} disabled={busy} slotProps={{ htmlInput: { maxLength: activeType === "Mobile" ? 25 : 254 } }} />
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
