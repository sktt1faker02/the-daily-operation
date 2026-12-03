import { createContext, useContext } from "react"

// Outside the automatic-update boundary, existing independent screens retain
// their own validation. Inside it, only a verified completion unlocks balances.
export const CreditReadiness = createContext(true)
export const useCreditReadiness = () => useContext(CreditReadiness)
