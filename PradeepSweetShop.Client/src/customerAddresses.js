export function addressToForm(address, customer) {
  const mobile = customer?.contacts?.find(contact => contact.contactType === "Mobile" && contact.isPrimary)?.normalizedValue || "";
  const email = customer?.contacts?.find(contact => contact.contactType === "Email" && contact.isPrimary)?.normalizedValue || "";
  return { name: address?.recipientName || customer?.fullName || "", phone: address?.recipientPhone || mobile,
    email, address: address?.addressLine1 || "", address2: address?.addressLine2 || "",
    landmark: address?.landmark || "", city: address?.city || "", district: address?.district || "",
    state: address?.state || "", pincode: address?.pincode || "", label: address?.label || "Home", notes: "" };
}
export function formToAddress(form, isDefault = false) {
  return { label: form.label.trim() || null, recipientName: form.name.trim(), recipientPhone: form.phone.trim(),
    addressLine1: form.address.trim(), addressLine2: form.address2.trim() || null,
    landmark: form.landmark.trim() || null, city: form.city.trim(), district: form.district.trim() || null,
    state: form.state.trim(), pincode: form.pincode.trim(), isDefault };
}
