import { useState, useEffect, useRef } from "react";
import { Alert, Box, Button, Checkbox, Container, Dialog, DialogTitle, DialogContent, DialogActions, FormControlLabel, Pagination, Paper, Stack, TextField, Typography } from "@mui/material";
import { api } from "../api";
import { useCustomer } from "../context/customerContext";
import CustomerSignIn from "../components/CustomerSignIn";
import { addressToForm, formToAddress } from "../customerAddresses";

function AddressEditor({ address, customer, onClose, onSaved }) {
  const [form, setForm] = useState(() => addressToForm(address, customer));
  const [isDefault, setIsDefault] = useState(address?.isDefault || false);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const clientId = useRef(crypto.randomUUID());
  const fields = [
    ["label", "Address label", 30], ["name", "Recipient name", 100, true, "name"],
    ["phone", "Recipient mobile", 25, true, "tel"], ["address", "House, building and street", 200, true, "address-line1"],
    ["address2", "Locality", 200, false, "address-line2"], ["landmark", "Landmark", 150],
    ["city", "City / town", 100, true, "address-level2"], ["district", "District", 100],
    ["state", "State", 100, true, "address-level1"], ["pincode", "Pincode", 6, true, "postal-code"]
  ];
  const submit = async event => {
    event.preventDefault(); if (busy) return;
    setBusy(true); setError("");
    try {
      await api.saveCustomerAddress({ ...formToAddress(form, isDefault), rowVersion: address?.rowVersion, clientId: clientId.current }, address?.id);
      await onSaved(); onClose();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  };
  return <Dialog open onClose={busy ? undefined : onClose} fullWidth maxWidth="sm"><Box component="form" onSubmit={submit}>
    <DialogTitle>{address ? "Edit delivery address" : "Add delivery address"}</DialogTitle>
    <DialogContent><Stack spacing={2} sx={{ pt: 1 }}>
      {error && <Alert severity="error">{error}</Alert>}
      {fields.map(([name, label, maxLength, required, autoComplete]) => <TextField key={name} name={name} label={label} required={required} autoComplete={autoComplete}
        type={name === "phone" ? "tel" : "text"} value={form[name]} disabled={busy} onChange={event => {
          setForm(prev => ({ ...prev, [name]: event.target.value })); clientId.current = crypto.randomUUID();
        }} slotProps={{ htmlInput: { maxLength, inputMode: name === "pincode" ? "numeric" : undefined, pattern: name === "pincode" ? "[0-9]{6}" : undefined } }} />)}
      <FormControlLabel control={<Checkbox checked={isDefault} disabled={busy} onChange={event => setIsDefault(event.target.checked)} />} label="Use as my default delivery address" />
    </Stack></DialogContent>
    <DialogActions><Button onClick={onClose} disabled={busy}>Cancel</Button><Button type="submit" variant="contained" disabled={busy}>{busy ? "Saving..." : "Save address"}</Button></DialogActions>
  </Box></Dialog>;
}

function ProfileEditor({ customer, onSaved }) {
  const [name, setName] = useState(customer.fullName);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState("");
  const save = async event => {
    event.preventDefault(); if (busy) return;
    setBusy(true); setMessage("");
    try { await api.updateCustomer({ fullName: name.trim(), rowVersion: customer.rowVersion }); await onSaved(); setMessage("Profile updated."); }
    catch (failure) { setMessage(failure.message); }
    finally { setBusy(false); }
  };
  return <Box component="form" onSubmit={save}><Stack spacing={2}>
    {message && <Alert severity="info">{message}</Alert>}
    <TextField label="Your full name" autoComplete="name" required value={name} disabled={busy} onChange={event => setName(event.target.value)} slotProps={{ htmlInput: { minLength: 2, maxLength: 100 } }} />
    <Button type="submit" disabled={busy}>Save profile</Button>
  </Stack></Box>;
}

function SignedInAccount({ customer, addresses, refresh, logout, setCurrentPage, setTrackedOrder }) {
  const [editor, setEditor] = useState(null);
  const [linking, setLinking] = useState(false);
  const [reauthenticate, setReauthenticate] = useState(false);
  const [message, setMessage] = useState("");
  const [orders, setOrders] = useState([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [deleteTarget, setDeleteTarget] = useState(null);
  const [busy, setBusy] = useState(false);
  const [ordersLoading, setOrdersLoading] = useState(true);
  useEffect(() => {
    let disposed = false;
    api.customerOrders(page).then(data => { if (!disposed) { setOrders(data.items); setTotal(data.total); } })
      .catch(error => { if (!disposed) setMessage(error.message); }).finally(() => { if (!disposed) setOrdersLoading(false); });
    return () => { disposed = true; };
  }, [page]);
  const remove = async () => {
    if (busy || !deleteTarget) return;
    setBusy(true); setMessage("");
    try {
      if (deleteTarget.kind === "address") await api.deleteCustomerAddress(deleteTarget.id);
      else await api.removeCustomerContact(deleteTarget.id);
      await refresh(); setDeleteTarget(null);
    } catch (error) { setMessage(error.message); }
    finally { setBusy(false); }
  };
  const signOut = async all => {
    if (busy) return; setBusy(true);
    try { await logout(all); }
    catch (error) { setMessage(error.message); setBusy(false); }
  };
  const track = async order => {
    try { setTrackedOrder(await api.trackOrder(order.orderNumber, order.trackingToken)); setCurrentPage("track"); }
    catch (error) { setMessage(error.message); }
  };
  return <Stack spacing={3}>
    <Stack direction={{ xs: "column", sm: "row" }} spacing={1} sx={{ justifyContent: "space-between" }}>
      <Typography variant="h4">My account</Typography><Stack direction="row"><Button disabled={busy} onClick={() => signOut(false)}>Sign out</Button><Button disabled={busy} onClick={() => signOut(true)}>Sign out everywhere</Button></Stack>
    </Stack>
    {message && <Alert severity="info" onClose={() => setMessage("")}>{message}</Alert>}
    <Paper variant="outlined" sx={{ p: 3, borderRadius: 3 }}><Typography variant="h6" sx={{ mb: 2 }}>Customer profile</Typography><ProfileEditor customer={customer} onSaved={refresh} /></Paper>
    <Paper variant="outlined" sx={{ p: 3, borderRadius: 3 }}><Typography variant="h6">Verified login contacts</Typography>
      {customer.contacts.map(contact => <Stack key={contact.id} direction="row" sx={{ justifyContent: "space-between", overflowWrap: "anywhere", alignItems: "center" }}>
        <Typography>{contact.normalizedValue}{contact.isPrimary ? " · Primary" : ""}</Typography>
        <Button onClick={() => setDeleteTarget({ id: contact.id, kind: "contact" })}>Remove</Button>
      </Stack>)}
      <Button onClick={() => { setLinking(prev => !prev); setReauthenticate(false); }}>Add verified mobile or email</Button>
      <Button onClick={() => { setReauthenticate(prev => !prev); setLinking(false); }}>Verify identity again</Button>
      <Typography variant="caption" sx={{ display: "block" }}>Contact changes require a sign-in within the last 5 minutes. Verify your identity again if asked.</Typography>
      {linking && <CustomerSignIn linking initialName={customer.fullName} onSuccess={() => setLinking(false)} />}
      {reauthenticate && <CustomerSignIn initialName={customer.fullName} onSuccess={() => setReauthenticate(false)} />}
    </Paper>
    <Paper variant="outlined" sx={{ p: 3, borderRadius: 3 }}><Stack direction="row" sx={{ justifyContent: "space-between" }}><Typography variant="h6">Saved delivery addresses</Typography><Button onClick={() => setEditor({})}>Add address</Button></Stack>
      {!addresses.length && <Typography color="text.secondary">No saved addresses yet. Add one here or at checkout.</Typography>}
      {addresses.map(address => <Box key={address.id} sx={{ py: 2, borderBottom: "1px solid", borderColor: "divider" }}>
        <Typography sx={{ fontWeight: 700 }}>{address.label || "Address"}{address.isDefault ? " · Default" : ""}</Typography>
        <Typography>{address.recipientName} · {address.recipientPhone}</Typography>
        <Typography>{[address.addressLine1, address.addressLine2, address.landmark, address.city, address.district, address.state, address.pincode].filter(Boolean).join(", ")}</Typography>
        <Button onClick={() => setEditor(address)}>Edit</Button><Button color="error" onClick={() => setDeleteTarget({ id: address.id, kind: "address" })}>Delete</Button>
      </Box>)}
    </Paper>
    <Paper variant="outlined" sx={{ p: 3, borderRadius: 3 }}><Typography variant="h6">My orders</Typography>
      {ordersLoading ? <Typography>Loading orders...</Typography> : !orders.length ? <Typography color="text.secondary">Your new orders will appear here. Historical guest orders are not attached automatically.</Typography> : orders.map(order => <Box key={order.id} sx={{ py: 2, overflowWrap: "anywhere", borderBottom: "1px solid", borderColor: "divider" }}>
        <Typography sx={{ fontWeight: 700 }}>{order.orderNumber}</Typography><Typography>{order.orderStatus} · ₹{order.totalAmount.toFixed(2)}</Typography>
        <Typography variant="body2">{order.deliveryAddress}</Typography><Button onClick={() => track(order)}>Track order</Button>
      </Box>)}
      {total > 20 && <Pagination count={Math.ceil(total / 20)} page={page} onChange={(_, value) => { setOrdersLoading(true); setPage(value); }} />}
    </Paper>
    {editor && <AddressEditor address={editor.id ? editor : null} customer={customer} onClose={() => setEditor(null)} onSaved={refresh} />}
    <Dialog open={!!deleteTarget} onClose={busy ? undefined : () => setDeleteTarget(null)}><DialogTitle>{deleteTarget?.kind === "address" ? "Delete saved address?" : "Remove login contact?"}</DialogTitle>
      <DialogContent>{deleteTarget?.kind === "address" ? "This removes the saved address from your account. Existing orders keep their original delivery details." : "You will no longer be able to sign in with this contact. At least one verified login contact must remain, and Cash on Delivery orders require a verified mobile number."}</DialogContent>
      <DialogActions><Button onClick={() => setDeleteTarget(null)} disabled={busy}>Cancel</Button><Button color="error" disabled={busy} onClick={remove}>Confirm</Button></DialogActions>
    </Dialog>
  </Stack>;
}

export default function CustomerAccountPage(props) {
  const context = useCustomer();
  return <Container maxWidth="md">
    {context.loading ? <Typography>Checking your session...</Typography> : context.error ? <Alert severity="error" action={<Button onClick={() => context.refresh().catch(() => {})}>Retry</Button>}>{context.error}</Alert> : context.customer ?
      <SignedInAccount key={context.customer.id} {...context} {...props} /> :
      <Paper variant="outlined" sx={{ maxWidth: 520, mx: "auto", p: 3, borderRadius: 3 }}><CustomerSignIn /></Paper>}
  </Container>;
}
