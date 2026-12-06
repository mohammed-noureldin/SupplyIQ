import React from "react";
import ReactDOM from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import { AppProvider } from "./context/AppContext";
import { PurchasingProvider } from "./context/PurchasingContext";
import App from "./App";
import "./index.css";

ReactDOM.createRoot(document.getElementById("root")).render(
  <React.StrictMode>
    <BrowserRouter>
      <AppProvider>
        <PurchasingProvider>
          <App />
        </PurchasingProvider>
      </AppProvider>
    </BrowserRouter>
  </React.StrictMode>,
);
