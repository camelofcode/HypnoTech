function ConfigViewModel(data) {
    "use strict";
    var self = this;
    var saved = { email: {}, mainSite: {}, paypal: {}, stripe: {} };

    // Field names match the section_property bindings in the settings tabs.
    function createSetting(field, displayName, value, secret) {
        var [section, property] = field.split("_");
        self[field] = ko.observable(value);
        if (!secret) {
            saved[section][property] = value;
        }

        return function () {
            // Only submit the edited tab, without drafts from other open editors.
            var update = Object.assign({}, saved[section]);
            update[property] = self[field]();
            var config = {};
            config[section] = update;

            return ajax.post("/Settings/Config/Save", { config: config }).done(function () {
                if (!secret) {
                    saved[section][property] = update[property];
                }
                messages.confirmation(displayName + " Updated");
            }).fail(function () {
                messages.danger("Could not save " + displayName + ". Check the value and try again.");
            });
        };
    }

    function createSwitch(field, displayName, value) {
        var save = createSetting(field, displayName, value);
        self[field].subscribe(save);
    }

    function createTextField(field, displayName, value, validate, secret) {
        var save = createSetting(field, displayName, value || "", secret);
        var editing = self["editing_" + field] = ko.observable(false);
        var original;

        self["edit_" + field] = function () {
            original = self[field]();
            if (secret) {
                self["revealed_" + field]("");
                self[field]("");
            }
            editing(true);
        };

        self["cancelEdit_" + field] = function () {
            self[field](original);
            editing(false);
        };

        self["save_" + field] = function () {
            if (validate && !validate(self[field]())) {
                return;
            }
            if (self[field]().trim() === "") {
                self["cancelEdit_" + field]();
                return;
            }

            save().done(function () {
                if (secret) {
                    self[field]("••••••••");
                }
                editing(false);
            });
        };
    }

    function createSecretField(field, displayName, configured) {
        createTextField(field, displayName, configured ? "••••••••" : "", null, true);
        var revealed = self["revealed_" + field] = ko.observable("");
        self["toggleReveal_" + field] = function () {
            if (revealed()) {
                revealed("");
                return;
            }

            ajax.post("/Settings/Config/Reveal", { field: field }).done(function (response) {
                if (!self["editing_" + field]()) {
                    revealed(response.value);
                }
            }).fail(function () {
                messages.danger("Could not reveal " + displayName + ".");
            });
        };
    }

    if (data.paypal) {
        createTextField("paypal_apiClientId", "PayPal API Client ID", data.paypal.apiClientId);
        createSecretField("paypal_apiClientSecret", "PayPal API Client Secret", data.paypal.hasApiClientSecret);
        createTextField("paypal_apiUrl", "PayPal API URL", data.paypal.apiUrl);
        createTextField("paypal_salesUrl", "PayPal Sales URL", data.paypal.salesUrl);
        createTextField("paypal_paymentCompleteUrl", "PayPal Payment Complete URL", data.paypal.paymentCompleteUrl);
        createTextField("paypal_paymentCancelledUrl", "PayPal Payment Cancelled URL", data.paypal.paymentCancelledUrl);
        createSwitch("paypal_isProduction", "PayPal Mode", data.paypal.isProduction);
    }

    if (data.stripe) {
        createSwitch("stripe_enabled", "Stripe Enabled", data.stripe.enabled);
        createTextField("stripe_publishableKey", "Stripe Publishable Key", data.stripe.publishableKey);
        createSecretField("stripe_secretKey", "Stripe Secret Key", data.stripe.hasSecretKey);
        createSecretField("stripe_webhookSecret", "Stripe Webhook Secret", data.stripe.hasWebhookSecret);
        createTextField("stripe_returnUrl", "Stripe Return URL", data.stripe.returnUrl);
        createTextField("stripe_currency", "Stripe Currency", data.stripe.currency);
        createTextField("stripe_allowedShippingCountries", "Stripe Shipping Countries", data.stripe.allowedShippingCountries);
        createSwitch("stripe_isProduction", "Stripe Mode", data.stripe.isProduction);
    }

    createTextField("email_smtpServer", "Email SMTP Server", data.email.smtpServer);
    createTextField("email_smtpPort", "SMTP Port", String(data.email.smtpPort), function (port) {
        if (!/^\d+$/.test(port) || Number(port) < 1 || Number(port) > 65535) {
            messages.danger("Enter an SMTP port between 1 and 65535.");
            return false;
        }
        return true;
    });
    createSwitch("email_useStartTls", "STARTTLS", data.email.useStartTls);
    createTextField("email_mailboxUser", "Email Mailbox User", data.email.mailboxUser);
    createTextField("email_mailboxPassword", "Email Mailbox Password", data.email.mailboxPassword);
    createTextField("email_sender", "Email Sender", data.email.sender);
    createTextField("email_defaultRecipient", "Email Default Recipient", data.email.defaultRecipient);
    createSwitch("email_enableEmails", "Emails Enabled", data.email.enableEmails);

    createTextField("mainSite_url", "Main Site URL", data.mainSite.url);
    createTextField("mainSite_apiKey", "Main Site API Key", data.mainSite.apiKey);
}
