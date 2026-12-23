/*
 * QUANTCONNECT.COM - Democratizing Finance, Empowering Individuals.
 * Lean Algorithmic Trading Engine v2.0. Copyright 2014 QuantConnect Corporation.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
*/


using System;
using System.Linq;
using NUnit.Framework;
using QuantConnect.Data;
using QuantConnect.Data.Market;
using QuantConnect.Orders;
using QuantConnect.Orders.Fills;
using QuantConnect.Securities;
using QuantConnect.Securities.Equity;
using QuantConnect.Tests.Common.Data;

namespace QuantConnect.Tests.Common.Orders.Fills
{
    public partial class EquityFillModelTests
    {
        private const decimal OneSidedBidClose = 405.355m;
        private const decimal OneSidedAskClose = 408.29m;
        private const decimal OneSidedTradeClose = 403.75m;

        // A market order must not fill at the opposite side of a one-sided quote bar.
        // The bar has no quote for the order's side, so the fill falls back to trade data,
        // as FillModel.GetPrices already does.
        [TestCase(-100, false, true)] // sell, ask-only bar
        [TestCase(100, true, false)]  // buy, bid-only bar
        public void MarketFillIgnoresOppositeSideOfOneSidedQuoteBar(int quantity, bool hasBid, bool hasAsk)
        {
            var (model, parameters) = SetUpOneSidedQuoteBarFill(quantity, hasBid, hasAsk);

            var fill = model.Fill(parameters).Single();

            Assert.AreEqual(OrderStatus.Filled, fill.Status);
            Assert.AreEqual(OneSidedTradeClose, fill.FillPrice);
        }

        // Controls: when the order's side is present in the bar, it is used.
        [TestCase(-100, true, true)]  // sell, two-sided bar -> bid
        [TestCase(100, true, true)]   // buy, two-sided bar -> ask
        [TestCase(-100, true, false)] // sell, bid-only bar -> bid
        [TestCase(100, false, true)]  // buy, ask-only bar -> ask
        public void MarketFillUsesOrderSideOfQuoteBar(int quantity, bool hasBid, bool hasAsk)
        {
            var (model, parameters) = SetUpOneSidedQuoteBarFill(quantity, hasBid, hasAsk);

            var fill = model.Fill(parameters).Single();

            Assert.AreEqual(OrderStatus.Filled, fill.Status);
            Assert.AreEqual(quantity < 0 ? OneSidedBidClose : OneSidedAskClose, fill.FillPrice);
        }

        private (EquityFillModel, FillModelParameters) SetUpOneSidedQuoteBarFill(int quantity, bool hasBid, bool hasAsk)
        {
            var configTradeBar = CreateTradeBarConfig(Symbols.SPY);
            var configQuoteBar = new SubscriptionDataConfig(configTradeBar, typeof(QuoteBar));
            var configProvider = new MockSubscriptionDataConfigProvider(configQuoteBar);
            configProvider.SubscriptionDataConfigs.Add(configTradeBar);
            var equity = CreateEquity(configTradeBar);
            equity.SetLocalTimeKeeper(TimeKeeper.GetLocalTimeKeeper(TimeZones.NewYork));

            var orderTime = new DateTime(2014, 6, 24, 11, 0, 0).ConvertToUtc(equity.Exchange.TimeZone);
            var barTime = new DateTime(2014, 6, 24, 11, 0, 0).AddMinutes(-1);

            var bidBar = hasBid ? new Bar(405m, 405.5m, 404m, OneSidedBidClose) : null;
            var askBar = hasAsk ? new Bar(420m, 420m, OneSidedAskClose, OneSidedAskClose) : null;
            equity.SetMarketPrice(new TradeBar(barTime, Symbols.SPY, 403.40m, 407.37m, 403.40m, OneSidedTradeClose, 1697));
            equity.SetMarketPrice(new QuoteBar(barTime, Symbols.SPY, bidBar, 100, askBar, 280));

            var model = (EquityFillModel)equity.FillModel;
            var order = new MarketOrder(Symbols.SPY, quantity, orderTime);
            var parameters = new FillModelParameters(equity, order, configProvider, Time.OneHour, null);
            return (model, parameters);
        }
    }
}
