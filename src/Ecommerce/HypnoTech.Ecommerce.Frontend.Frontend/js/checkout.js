//checkout.js
function CheckoutItemViewModel(data) {
    var self = this;

    self.displayName = ko.observable(data.displayName);
    self.quantity = ko.observable(data.quantity);
    self.rowPrice = ko.observable(data.rowPrice);
    self.merchId = ko.observable(data.summary.merchId);
    self.optionId = ko.observable(data.summary.optionId);

    self.formattedRowPrice = ko.pureComputed(function () {
        return utilities.formatCurrency(self.rowPrice());
    });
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

function CheckoutViewModel(countries) {
    var self = this;

    //Address Fields
    self.name = ko.observable("").extend({ required: true });
    self.address1 = ko.observable("").extend({ required: true });
    self.address2 = ko.observable("");
    self.town = ko.observable("").extend({ required: true });
    self.countryCode = ko.observable(null).extend({ required: true });
    self.postalCode = ko.observable(""); // paypal validation
    self.region = ko.observable("").extend({ required: true });
    self.countries = ko.observableArray([]);

    self.errors = ko.validation.group(self);

    //Cart
    self.items = ko.observableArray([]);
    self.subTotal = ko.observable(0);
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
            options.push(new DeliveryOptionsViewModel("Standard delivery (" + self.formattedPostage() + ")", false));
            if (surcharge != null) {
                var tracked = utilities.formatCurrency(quote.postage + surcharge);
                options.push(new DeliveryOptionsViewModel("Tracked delivery (" + tracked + ")", true));
            }
        }
        self.specialDelivery(!!(quote && quote.tracked));
        self.deliveryOptions(options);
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
    function populateCheckout() {
        if (quoteRequest) {
            quoteRequest.abort();
        }
        var cart = readCartFromCookie();
        var hasCountry = !!self.countryCode();
        if (cart && cart.length) {
            self.calculating(true);
            quoteRequest = ajax.post(hasCountry ? "/Checkout/GetDetails" : "/Basket/GetDetails",
                {
                    specialDelivery: self.specialDelivery(),
                    countryCode: self.countryCode(),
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
                    updateDelivery(hasCountry ? data : null);
            }).always(function () {
                self.calculating(false);
            });
        } else {
            self.items([]);
            self.subTotal(0);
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
        var cart = readCartFromCookie();
        var updatedCart = [];
        var oneRemoved = false;
        if (cart) {
            for (var i = 0; i < cart.length; i++) {
                var cartItem = cart[i];
                if (matchesCartItem(cartItem, item)) {
                    if (removeOne && oneRemoved) {
                        updatedCart.push(cartItem);
                    } else {
                        if (removeOne) {
                            oneRemoved = true;
                        }
                        continue;
                    }
                } else {
                    updatedCart.push(cartItem);
                }
            }
            writeCartToCookie(updatedCart);
            events.trigger("cart:updated");
        }
    };

    self.clearCart = function () {
        writeCartToCookie([]);
        events.trigger("cart:updated");
    };

    events.on("cart:updated", function () {
        if (self.stripeActive()) {
            self.editDelivery();
        }
        populateCheckout();
    });

    self.countryCode.subscribe(function () {
        populateCheckout();
    });

    self.specialDelivery.subscribe(function () {
        if (!self.calculating() && self.trackingSurcharge() != null) {
            populateCheckout();
        }
    });

    $(document).ready(function () {
        updateCookieName();
        populateCheckout();
    });
}
