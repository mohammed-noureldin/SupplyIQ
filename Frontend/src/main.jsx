import React from "react";
import ReactDOM from "react-dom/client";
import { HashRouter } from "react-router-dom";
import { AppProvider } from "./context/AppContext";
import { LanguageProvider } from "./i18n";
import { PurchasingProvider } from "./context/PurchasingContext";
import App from "./App";
import "./index.css";

ReactDOM.createRoot(document.getElementById("root")).render(
  <React.StrictMode>
    <LanguageProvider>
    <HashRouter>
      <AppProvider>
        <PurchasingProvider>
          <App />
        </PurchasingProvider>
      </AppProvider>
    </HashRouter>
    </LanguageProvider>
  </React.StrictMode>,
);
