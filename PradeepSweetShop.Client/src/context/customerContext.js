import { createContext, useContext } from "react";
export const CustomerContext = createContext(null);
export function useCustomer() { return useContext(CustomerContext); }
