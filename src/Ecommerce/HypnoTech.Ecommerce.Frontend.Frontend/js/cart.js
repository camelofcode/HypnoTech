//cart.js
var cookieName = "hypnotech-cart";

function updateCookieName() {
    var element = document.getElementById("cart-cookie-name");
    if (element) {
        cookieName = element.value;
    }
}

function writeCartToCookie(cart) {
    updateCookieName();
    Cookies.set(cookieName, JSON.stringify(cart));
    if (cart.length === 0) {
        Cookies.expire(cookieName + "-promotion");
    }
}

function readCartFromCookie() {
    updateCookieName();
    var cookie = Cookies.get(cookieName);
    return cookie ? JSON.parse(cookie) : [];
}

function matchesCartItem(cartItem, item) {
    return cartItem.merchId === item.merchId() && (cartItem.optionId || "") === (item.optionId() || "");
}

// A per-order limit can put copies of the same variant on separate price lines.
function removeCartUnits(item, quantity) {
    var remaining = readCartFromCookie().filter(function (unit) {
        if (quantity > 0 && matchesCartItem(unit, item)) {
            quantity--;
            return false;
        }
        return true;
    });
    writeCartToCookie(remaining);
    events.trigger("cart:updated");
    if (remaining.length === 0) {
        events.trigger("cart:emptied");
    }
}

events.on("cart:addItem", function (item) {
    var cart = readCartFromCookie();
    cart.push(item);
    writeCartToCookie(cart);

    events.trigger("cart:updated");
});

events.on("cart:clear", function () {
    writeCartToCookie([]);
    events.trigger("cart:updated");
    events.trigger("cart:emptied");
});

function CartCountViewModel() {
    var self = this;
    self.count = ko.observable(0);

    self.showCartIcon = ko.pureComputed(function () {
        return self.count() > 0;
    });

    self.animateCart  = function () {
        var target = $("#cartIcon");
        target.addClass("animated").addClass("heartBeat");
        setTimeout(function () {
            target.removeClass("animated").removeClass("heartBeat");
        }, 500);
    };

    function setCount() {
        var cart = readCartFromCookie();
        self.count(cart ? cart.length : 0);
    }

    events.on("cart:updated", function () {
        setCount();
        self.animateCart();
    });
}

function CartItemViewModel(data) {
    var self = this;

    self.displayName = ko.observable(data.displayName);
    self.quantity = ko.observable(data.quantity);
    self.rowPrice = ko.observable(data.rowPrice);
    self.promotionName = data.promotionName;
    self.discount = data.discount || 0;
    self.formattedOriginalRowPrice = self.discount ? utilities.formatCurrency(data.originalUnitPrice * data.quantity) : "";
    self.merchId = ko.observable(data.summary.merchId);
    self.optionId = ko.observable(data.summary.optionId);

    self.formattedRowPrice = ko.pureComputed(function () {
        return utilities.formatCurrency(self.rowPrice());
    });
}

function PromotionCodeViewModel() {
    var self = this;
    self.entry = ko.observable("");
    self.submitted = ko.observable("");
    self.message = ko.observable("");
    self.deliveryMessage = ko.observable("");
    self.applied = ko.observable(false);

    self.apply = function () {
        updateCookieName();
        var code = self.entry().trim();
        if (code) {
            Cookies.set(cookieName + "-promotion", code);
        } else {
            Cookies.expire(cookieName + "-promotion");
        }
        events.trigger("cart:updated");
    };

    self.remove = function () {
        self.entry("");
        self.apply();
    };

    self.read = function () {
        updateCookieName();
        var code = Cookies.get(cookieName + "-promotion") || "";
        if (self.submitted() !== code) {
            self.submitted(code);
            self.entry(code);
            self.update(null);
        }
        return code;
    };

    self.update = function (quote) {
        self.message(quote && quote.promotionCodeMessage || "");
        self.deliveryMessage(quote && quote.deliveryMessage || "");
        self.applied(!!(quote && quote.appliedPromotionCode));
    };
}

function BasketRewardViewModel(reward) {
    this.displayName = reward.displayName;
    this.promotionName = reward.promotionName;
    if (reward.subTotalChange < 0) {
        this.addLabel = "Add and save " + utilities.formatCurrency(-reward.subTotalChange);
    } else {
        this.addLabel = reward.subTotalChange === 0
            ? "Add free" : "Add for " + utilities.formatCurrency(reward.subTotalChange);
    }
    this.repricesBasket = reward.subTotalChange !== reward.unitPrice;
    this.add = function () {
        events.trigger("cart:addItem", reward.summary);
    };
}

function CartViewModel() {
    var self = this;

    self.items = ko.observableArray([]);
    self.rewardChoices = ko.observableArray([]);
    self.promotion = new PromotionCodeViewModel();
    self.subTotal = ko.observable(0);
    self.discount = ko.observable(0);
    self.formattedDiscount = ko.pureComputed(function () {
        return utilities.formatCurrency(self.discount());
    });

    self.formattedSubtotal = ko.pureComputed(function () {
        return utilities.formatCurrency(self.subTotal());
    });

    var cartRequest;
    function populateCart() {
        if (cartRequest) {
            cartRequest.abort();
        }
        var cart = readCartFromCookie();
        if (cart) {
            cartRequest = ajax.post("/Basket/GetDetails", {
                items: cart,
                promotionCode: self.promotion.read()
            }).done(function (data) {
                self.items([]);
                for (var i = 0; i < data.items.length; i++) {
                    self.items.push(new CartItemViewModel(data.items[i]));
                }
                self.subTotal(data.subTotal);
                self.discount(data.discount || 0);
                self.promotion.update(data);
                self.rewardChoices((data.rewardChoices || []).map(function (reward) {
                    return new BasketRewardViewModel(reward);
                }));
            });
        } else {
            self.items([]);
            self.rewardChoices([]);
        }
    }

    self.removeItem = function (item) {
        removeCartUnits(item, item.quantity());
    };

    self.clearCart = function () {
        writeCartToCookie([]);
        events.trigger("cart:updated");
        events.trigger("cart:emptied");
    };

    events.on("cart:updated", function () {
        populateCart();
    });

    $(document).ready(function () {
        updateCookieName();
        events.trigger("cart:updated");
    });
}
