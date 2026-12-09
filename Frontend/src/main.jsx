import React from "react";
import ReactDOM from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import { AppProvider } from "./context/AppContext";
import { LanguageProvider } from "./i18n";
import { PurchasingProvider } from "./context/PurchasingContext";
import App from "./App";
import "./index.css";

ReactDOM.createRoot(document.getElementById("root")).render(
  <React.StrictMode>
    <LanguageProvider>
    <BrowserRouter>
      <AppProvider>
        <PurchasingProvider>
          <App />
        </PurchasingProvider>
      </AppProvider>
    </BrowserRouter>
    </LanguageProvider>
  </React.StrictMode>,
);
