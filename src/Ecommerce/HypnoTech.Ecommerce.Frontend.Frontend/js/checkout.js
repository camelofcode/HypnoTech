//checkout.js
function CheckoutItemViewModel(data) {
    CartItemViewModel.call(this, data);
}

function CountryViewModel(data) {
    var self = this;

    self.name = ko.observable(data.displayText);
    self.code = ko.observable(data.code);
}

function DeliveryOptionsViewModel(text, value) {
    var self = this;

    self.text = ko.observable(text);
    self.value = ko.observable(value);
}

function CheckoutViewModel(countries, retry) {
    var self = this;

    //Address Fields
    var address = retry?.address || {};
    self.name = ko.observable(address.name || "").extend({ required: true });
    self.address1 = ko.observable(address.address1 || "").extend({ required: true });
    self.address2 = ko.observable(address.address2 || "");
    self.town = ko.observable(address.town || "").extend({ required: true });
    self.countryCode = ko.observable(address.countryCode || null).extend({ required: true });
    self.postalCode = ko.observable(address.postalCode || ""); // paypal validation
    self.region = ko.observable(address.region || "").extend({ required: true });
    self.countries = ko.observableArray([]);

    self.errors = ko.validation.group(self);

    //Cart
    self.items = ko.observableArray([]);
    self.promotion = new PromotionCodeViewModel();
    self.subTotal = ko.observable(0);
    self.discount = ko.observable(0);
    self.formattedDiscount = ko.pureComputed(function () {
        return utilities.formatCurrency(self.discount());
    });
    self.postage = ko.observable(0);
    self.total = ko.observable(0);

    for (var j = 0; j < countries.length; j++) {
        self.countries.push(new CountryViewModel(countries[j]));
    }

    self.deliveryOptions = ko.observableArray([]);
    self.specialDelivery = ko.observable(false);
    self.trackingSurcharge = ko.observable(null);
    self.showPostage = ko.pureComputed(function () {
        return self.deliveryOptions().length > 0;
    });

    self.formattedTrackingSurcharge = ko.pureComputed(function () {
        return utilities.formatCurrency(self.trackingSurcharge() || 0);
    });

    function updateDelivery(quote) {
        var options = [];
        var surcharge = quote ? quote.trackingSurcharge : null;
        self.trackingSurcharge(surcharge);
        self.postage(quote ? quote.postage : 0);
        self.total(quote ? quote.total : 0);
        if (quote) {
            var standard = quote.deliveryDiscount ? "Free standard delivery" : "Standard delivery (" + self.formattedPostage() + ")";
            options.push(new DeliveryOptionsViewModel(standard, false));
            if (surcharge != null) {
                var tracked = utilities.formatCurrency(quote.postage + surcharge);
                options.push(new DeliveryOptionsViewModel("Tracked delivery (" + tracked + ")", true));
            }
        }
        self.deliveryOptions(options);
        self.specialDelivery(!!(quote && quote.tracked));
    }

    self.formattedSubtotal = ko.pureComputed(function () {
        return utilities.formatCurrency(self.subTotal());
    });

    self.formattedPostage = ko.pureComputed(function () {
        return utilities.formatCurrency(self.postage());
    });

    self.formattedTotal = ko.pureComputed(function () {
        return utilities.formatCurrency(self.total());
    });

    var quoteRequest;
    self.calculating = ko.observable(false);
    function populateCheckout(tracked) {
        if (quoteRequest) {
            quoteRequest.abort();
        }
        var cart = readCartFromCookie();
        var hasCountry = !!self.countryCode();
        var promotionCode = self.promotion.read();
        if (cart && cart.length) {
            self.calculating(true);
            quoteRequest = ajax.post(hasCountry ? "/Checkout/GetDetails" : "/Basket/GetDetails",
                {
                    specialDelivery: tracked || self.specialDelivery(),
                    countryCode: self.countryCode(),
                    promotionCode: promotionCode,
                    items: cart
                }).done(function (data) {
                    if (!data) {
                        updateDelivery(null);
                        return;
                    }
                    self.items([]);
                    for (var i = 0; i < data.items.length; i++) {
                        self.items.push(new CheckoutItemViewModel(data.items[i]));
                    }

                    self.subTotal(data.subTotal);
                    self.discount(data.discount || 0);
                    self.promotion.update(data);
                    updateDelivery(hasCountry ? data : null);
            }).always(function () {
                self.calculating(false);
            });
        } else {
            self.items([]);
            self.subTotal(0);
            self.discount(0);
            updateDelivery(null);
        }
    }

    self.processing = ko.observable(false);
    self.paymentError = ko.observable("");
    self.stripeActive = ko.observable(false);
    var embeddedCheckout;

    function paymentFailed(message) {
        self.processing(false);
        self.paymentError(message);
        if (!document.getElementById("payment-error")) {
            $("<span class='text-danger d-block'>").text(message).insertAfter("#zip");
        }
    }

    function pay(url, onSuccess) {
        if (self.processing() || self.calculating()) {
            return;
        }
        $("#zip ~ .text-danger").remove();
        self.paymentError("");
        if (self.errors().length > 0) {
            self.errors.showAllMessages();
            return;
        }
        var cart = readCartFromCookie();
        if (!cart || !cart.length) {
            self.items([]);
            return;
        }
        self.processing(true);
        ajax.post(url, {
            summary: {
                expectedTotal: self.total(),
                promotionCode: self.promotion.submitted(),
                specialDelivery: self.specialDelivery(),
                countryCode: self.countryCode(),
                items: cart
            },
            address: {
                name: self.name(),
                address1: self.address1(),
                address2: self.address2(),
                town: self.town(),
                countryCode: self.countryCode(),
                postalCode: self.postalCode(),
                region: self.region()
            }
        }).done(function (data) {
            if (data.status === "SUCCESS") {
                onSuccess(data);
            } else {
                paymentFailed(data.validationMessage);
                events.trigger("cart:updated");
            }
        }).fail(function () {
            paymentFailed("Could not start payment. Please try again.");
        });
    }

    self.payWithPaypal = function () {
        pay("/Checkout/Pay", function (data) {
            Cookies.set("paypal_payment_id", data.order.paymentId);
            window.location = data.redirectUrl;
        });
    };

    self.payWithStripe = function () {
        pay("/Checkout/PayWithStripe", async function (data) {
            try {
                if (!window.Stripe) {
                    await new Promise(function (resolve, reject) {
                        var script = document.createElement("script");
                        script.src = "https://js.stripe.com/endive/stripe.js";
                        script.onload = resolve;
                        script.onerror = reject;
                        document.head.appendChild(script);
                    });
                }
                embeddedCheckout = await window.Stripe(data.publishableKey).createEmbeddedCheckoutPage({
                    fetchClientSecret: async function () { return data.clientSecret; }
                });
                self.stripeActive(true);
                embeddedCheckout.mount("#stripe-checkout");
                document.getElementById("stripe-checkout").scrollIntoView();
            } catch (error) {
                self.editDelivery();
                paymentFailed("Could not load Stripe. Check your connection and try again.");
            }
        });
    };

    self.editDelivery = function () {
        if (embeddedCheckout) {
            embeddedCheckout.destroy();
            embeddedCheckout = null;
        }
        self.stripeActive(false);
        self.processing(false);
    };

    self.decreaseQuantity = function (item) {
        self.removeItem(item, true);
    };

    self.increaseQuantity = function (item) {
        var cart = readCartFromCookie();
        cart.push({
            merchId: item.merchId(),
            optionId: item.optionId()
        });
        writeCartToCookie(cart);
        events.trigger("cart:updated");
    };

    self.removeAll = function (item) {
        self.removeItem(item, false);
    };

    self.removeItem = function (item, removeOne) {
        removeCartUnits(item, removeOne ? 1 : item.quantity());
    };

    self.clearCart = function () {
        writeCartToCookie([]);
        events.trigger("cart:updated");
    };

    self.specialDelivery.subscribe(function (tracked) {
        if (!self.calculating() && self.trackingSurcharge() != null) {
            history.replaceState({ ...history.state, hypnoTechTracked: tracked }, "");
            populateCheckout();
        }
    });

    window.addEventListener("pageshow", function () {
        // History navigation can restore the fields after pageshow without firing change.
        setTimeout(function () {
            $("input[data-bind], select[data-bind]").filter(function () {
                return this.value && ko.dataFor(this) === self;
            }).trigger("change");
        }, 0);
    });

    $(document).ready(function () {
        updateCookieName();
        // Let the basket and any preselected country initialise before quoting once.
        events.on("cart:updated", function () {
            if (self.stripeActive()) {
                self.editDelivery();
            }
            populateCheckout();
        });
        self.countryCode.subscribe(function (country) {
            populateCheckout(country && !self.showPostage() && history.state?.hypnoTechTracked);
        });
        populateCheckout(retry?.tracked);
    });
}
