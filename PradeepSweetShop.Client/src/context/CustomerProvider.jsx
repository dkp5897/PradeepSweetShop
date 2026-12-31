import { useState, useEffect, useCallback, useMemo, useRef } from "react";
import { api } from "../api";
import { writeStored } from "../storage";
import { CustomerContext } from "./customerContext";

export default function CustomerProvider({ children }) {
  const [customer, setCustomer] = useState(null);
  const [addresses, setAddresses] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const request = useRef(0);
  const clear = useCallback(() => {
    request.current++;
    setCustomer(null); setAddresses([]); setLoading(false);
    writeStored("delivery_details", null); writeStored("pending_checkout", null, true);
  }, []);
  const refresh = useCallback(() => {
    const version = ++request.current;
    return api.customerMe().then(async profile => {
      const saved = await api.customerAddresses();
      if (version === request.current) { setCustomer(profile); setAddresses(saved); setError(""); }
      writeStored("delivery_details", null);
      return profile;
    }).catch(failure => {
      if (failure.status === 401) { if (version === request.current) { setCustomer(null); setAddresses([]); } return null; }
      if (version === request.current) setError(failure.message);
      throw failure;
    }).finally(() => { if (version === request.current) setLoading(false); });
  }, []);
  useEffect(() => { refresh().catch(() => {}); }, [refresh]);
  useEffect(() => {
    window.addEventListener("customer-session-expired", clear);
    return () => window.removeEventListener("customer-session-expired", clear);
  }, [clear]);
  const logout = useCallback(async (all = false) => { await api.customerLogout(all); clear(); }, [clear]);
  const value = useMemo(() => ({ customer, addresses, loading, error, refresh, logout }), [customer, addresses, loading, error, refresh, logout]);
  return <CustomerContext.Provider value={value}>{children}</CustomerContext.Provider>;
}
